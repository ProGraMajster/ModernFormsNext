using System.Runtime.CompilerServices;
using ModernFormsNext;
using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.History;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class DesignerTransactionTests
{
    [Fact]
    public void CardRuntimeDesignerPreviewNeverReadsThreadAffineWindowSettings()
    {
        using var host = Testing.ModernFormsTestHost.Create();
        Exception? error = null;
        var worker = new Thread(() =>
        {
            error = Record.Exception(() =>
            {
                // The host settings flow with the execution context, but their UI thread does not.
                var settings = WindowKit.AvaloniaGlobals.GetService<WindowKit.Platform.IPlatformSettings>();
                Assert.Same(host.Services.Settings, settings);
                Assert.Throws<InvalidOperationException>(() => settings!.GetColorValues());
                using var session = CreateEmptySession();
                var card = session.AddControl("Card");
                session.SetPropertyValue(card, "Text", DesignPropertyValue.FromString("Preview"));
                using var bitmap = new SkiaSharp.SKBitmap(1000, 800);
                using var canvas = new SkiaSharp.SKCanvas(bitmap);
                using var renderer = new DesignerSurfaceRenderer();
                renderer.Render(new PaintEventArgs(bitmap.Info, canvas, 1), session, 1000, 800);
                Assert.Contains(session.OutputLines, line => line.Contains($"Runtime rendered {card.Name}", StringComparison.Ordinal));
            });
        });
        worker.Start();
        worker.Join();
        Assert.Null(error);
    }

    [Fact]
    public void CardToolboxGridPreviewAndNestedActionsRoundTrip()
    {
        using var session = CreateEmptySession();
        var item = Assert.Single(new DesignerToolboxService().GetItems(), i => i.TypeName == "Card");
        Assert.Equal("Containers", item.Category);
        var card = session.AddControl(item.TypeName);
        Assert.True(session.IsContainerNode(card));
        session.SelectNode(card);
        foreach (var (name, value) in new[] { ("Text", "Build"), ("Subtitle", "Details"), ("Variant", "Elevated"), ("Interactive", "True") })
        {
            var grid = new DesignerPropertyGridState(session);
            grid.SelectRow(new DesignerPropertyGridRow(FindProperty(grid.Properties, name)));
            Assert.True(grid.CommitSelectedValue(value));
        }
        var button = session.AddControl("Button");
        session.SetPropertyValue(button, "Dock", DesignPropertyValue.FromEnum(typeof(DockStyle).FullName!, "Bottom"));
        var serializer = DesignDocumentSerializer.Default;
        var document = serializer.Deserialize(serializer.Serialize(session.Document));
        Assert.Equal(button.Name, Assert.Single(Assert.Single(document.Controls).Children).Name);
        var code = new CSharpDesignerGenerator().Generate(document).Code;
        Assert.Contains("CardVariant.Elevated", code);
        Assert.Contains("Details", code);
        Assert.Contains("DockStyle.Bottom", code);
        Assert.Contains(card.Name + ".Controls.Add(", code);
        Assert.DoesNotContain(".Command =", code);
        ShapeDesignerTests.AssertGeneratedCodeCompiles(code);
        var parsed = new CSharpDesignerParser().Parse(code);
        Assert.True(parsed.Success, string.Join(" ", parsed.Diagnostics.Select(item => item.Message)));
        Assert.Equal(code, new CSharpDesignerGenerator().Generate(parsed.Document!).Code);
        using var preview = new Card();
        DesignerPreviewControl.Prepare(preview);
        var errors = new List<string>();
        DesignerSurfaceRenderer.ApplyPreviewProperties(preview, parsed.Document!.Controls.Single(), errors, includeLayout: false);
        Assert.Empty(errors);
        Assert.Equal("Details", preview.Subtitle);
        Assert.True(preview.Interactive);
        Assert.Equal(CardVariant.Elevated, preview.Variant);
        preview.Command = new DelegateCommand(() => Assert.Fail("Ran command"), () => throw new InvalidOperationException());
        preview.PerformClick();
    }

    [Fact]
    public void BeginCommitCreatesOneUndoUnit()
    {
        using var session = CreateSession(out var button);

        using (var transaction = session.Transactions.Begin("Edit button"))
        {
            session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Saved"));
            session.SetNodeBounds(button, new DesignBounds(20, 30, 160, 42));
            transaction.Commit();
        }

        Assert.True(session.Transactions.CanUndo);
        Assert.Equal("Edit button", session.Transactions.UndoDescription);
        Assert.True(session.Transactions.Undo());
        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
    }

    [Fact]
    public void ExplicitRollbackRestoresEveryRecordedChange()
    {
        using var session = CreateSession(out var button);
        using var transaction = session.Transactions.Begin("Failed edit");
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Temporary"));
        session.SetNodeBounds(button, new DesignBounds(90, 80, 170, 60));

        transaction.Rollback();

        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
        Assert.False(session.Transactions.CanUndo);
    }

    [Fact]
    public void DisposeWithoutCommitRollsBackAutomatically()
    {
        using var session = CreateSession(out var button);

        using (session.Transactions.Begin("Cancelled edit"))
            session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Temporary"));

        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.False(session.Transactions.CanUndo);
    }

    [Fact]
    public void NestedCommitJoinsOutermostUndoUnit()
    {
        using var session = CreateSession(out var button);
        using (var outer = session.Transactions.Begin("Edit button"))
        {
            session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("One"));
            using (var nested = session.Transactions.Begin("Nested layout"))
            {
                session.SetNodeBounds(button, new DesignBounds(40, 50, 180, 48));
                nested.Commit();
            }

            outer.Commit();
        }

        Assert.Equal("Edit button", session.Transactions.UndoDescription);
        session.Transactions.Undo();
        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
        Assert.False(session.Transactions.CanUndo);
    }

    [Fact]
    public void NestedRollbackLeavesEarlierOuterChangesIntact()
    {
        using var session = CreateSession(out var button);
        using (var outer = session.Transactions.Begin("Outer edit"))
        {
            session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Keep"));
            using (var nested = session.Transactions.Begin("Nested edit"))
            {
                session.SetPropertyValue(button, "Dock", DesignPropertyValue.FromString("Fill"));
                nested.Rollback();
            }

            Assert.False(button.Properties.ContainsKey("Dock"));
            outer.Commit();
        }

        Assert.Equal("Keep", button.Properties["Text"].GetString());
        session.Transactions.Undo();
        Assert.False(button.Properties.ContainsKey("Text"));
    }

    [Fact]
    public void OuterRollbackRevertsChangesFromCommittedInnerTransaction()
    {
        using var session = CreateSession(out var button);
        var outer = session.Transactions.Begin("Outer edit");
        session.SetPropertyValue(button, "Outer", DesignPropertyValue.FromInt32(1));
        using (var inner = session.Transactions.Begin("Inner edit"))
        {
            session.SetPropertyValue(button, "Inner", DesignPropertyValue.FromInt32(2));
            inner.Commit();
        }

        outer.Rollback();

        Assert.False(button.Properties.ContainsKey("Outer"));
        Assert.False(button.Properties.ContainsKey("Inner"));
        Assert.False(session.Transactions.CanUndo);
    }

    [Fact]
    public void LaterChangeFailureRollsBackEarlierChangeAndCreatesNoHistory()
    {
        using var session = CreateSession(out _);
        var value = 0;
        var thirdChangeApplied = false;
        var transaction = session.Transactions.Begin("Partially failing edit");
        session.Transactions.ExecuteChange(new DelegatingDesignerChange(
            apply: () => value = 1,
            revert: () => value = 0));

        Assert.Throws<ExpectedDesignerException>(() =>
        {
            session.Transactions.ExecuteChange(new DelegatingDesignerChange(
                apply: () => throw new ExpectedDesignerException(),
                revert: () => { }));
            thirdChangeApplied = true;
        });
        transaction.Dispose();

        Assert.Equal(0, value);
        Assert.False(thirdChangeApplied);
        Assert.False(session.Transactions.CanUndo);
        Assert.False(session.Transactions.HasActiveTransaction);
    }

    [Theory]
    [InlineData("Text", "Changed")]
    [InlineData("Dock", "Fill")]
    [InlineData("Anchor", "Top, Left, Right")]
    [InlineData("Padding", "1, 2, 3, 4")]
    [InlineData("Margin", "4, 3, 2, 1")]
    [InlineData("Location", "20, 30")]
    [InlineData("Size", "140, 45")]
    public void PropertyGridEditIsOneUndoableUnit(string propertyName, string value)
    {
        using var session = CreateSession(out var button);
        session.SelectNode(button);
        var state = new DesignerPropertyGridState(session);
        var property = FindProperty(state.Properties, propertyName);
        state.SelectRow(new DesignerPropertyGridRow(property));

        Assert.True(state.CommitSelectedValue(value));
        Assert.True(session.Transactions.CanUndo);
        Assert.False(session.Transactions.CanRedo);

        Assert.True(session.Transactions.Undo());
        Assert.False(session.Transactions.CanUndo);
        Assert.True(session.Transactions.CanRedo);
        Assert.Same(button, session.SelectedNode);
    }

    [Fact]
    public void NoOpPropertyChangeDoesNotCreateHistoryEntry()
    {
        using var session = CreateSession(out var button);

        session.SetNodeBounds(button, button.Bounds);

        Assert.False(session.Transactions.CanUndo);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void NoOpRenameMoveResizeAndEditorCommitCreateNoHistoryEntries()
    {
        using var session = CreateSession(out var button);
        session.SelectNode(button);
        session.MarkSaved();

        session.SetNodeName(button, button.Name);
        session.SetNodeBounds(button, button.Bounds);
        Assert.False(session.MoveSelectedNodeUp());
        using (var editor = session.Transactions.Begin("Editor OK without changes"))
        {
            DesignerModelMutationSnapshot.CaptureNode(button).RecordChanges(session.Transactions);
            editor.Commit();
        }

        Assert.False(session.Transactions.CanUndo);
        Assert.False(session.Transactions.CanRedo);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void AddControlUndoRedoRestoresIdentityBoundsSelectionAndSerialization()
    {
        using var session = CreateEmptySession();

        var button = session.AddControl("Button");
        var serialized = DesignDocumentSerializer.Default.Serialize(session.Document);
        Assert.Same(button, session.SelectedNode);

        session.Transactions.Undo();
        Assert.Empty(session.Document.Controls);
        Assert.Null(session.SelectedNode);

        session.Transactions.Redo();
        Assert.Same(button, Assert.Single(session.Document.Controls));
        Assert.Same(button, session.SelectedNode);
        Assert.Equal(serialized, DesignDocumentSerializer.Default.Serialize(session.Document));
    }

    [Fact]
    public void RemoveSubtreeUndoRedoRetainsChildrenPropertiesAndOrder()
    {
        var document = CreateDocument();
        var panel = document.Controls[0];
        var button = panel.Children.AddNode("Button", "buttonNested", new DesignBounds(5, 6, 90, 30));
        var label = panel.Children.AddNode("Label", "labelNested", new DesignBounds(7, 40, 80, 24));
        button.Properties["Text"] = DesignPropertyValue.FromString("Nested");
        using var session = CreateSession(document);
        session.SelectNode(panel);

        Assert.True(session.DeleteNode(panel));
        Assert.Empty(session.Document.Controls);

        session.Transactions.Undo();
        var restored = Assert.Single(session.Document.Controls);
        Assert.Same(panel, restored);
        Assert.Equal([button, label], restored.Children);
        Assert.Equal("Nested", restored.Children[0].Properties["Text"].GetString());
        Assert.Same(panel, session.SelectedNode);

        session.Transactions.Redo();
        Assert.Empty(session.Document.Controls);
    }

    [Fact]
    public void ReorderUndoRedoPreservesExactChildSequence()
    {
        var document = CreateDocument();
        var first = document.Controls[0];
        var second = document.Controls.AddNode("Label", "label1", new DesignBounds(20, 50, 80, 24));
        var third = document.Controls.AddNode("TextBox", "textBox1", new DesignBounds(20, 80, 120, 28));
        using var session = CreateSession(document);
        session.SelectNode(second);

        Assert.True(session.MoveSelectedNodeUp());
        Assert.Equal([second, first, third], document.Controls);
        session.Transactions.Undo();
        Assert.Equal([first, second, third], document.Controls);
        session.Transactions.Redo();
        Assert.Equal([second, first, third], document.Controls);
    }

    [Fact]
    public void ReparentUndoRedoRestoresParentIndexAndLogicalBounds()
    {
        var document = CreateDocument();
        var panel = document.Controls[0];
        panel.TypeName = "Panel";
        panel.Bounds = new DesignBounds(100, 100, 300, 200);
        var button = document.Controls.AddNode("Button", "button2", new DesignBounds(130, 140, 90, 30));
        using var session = CreateSession(document);

        Assert.True(session.MoveNodeToOutlineTarget(button, panel));
        Assert.Same(panel, session.FindParent(button));

        session.Transactions.Undo();
        Assert.Null(session.FindParent(button));
        Assert.Same(button, document.Controls[1]);
        Assert.Equal(new DesignBounds(130, 140, 90, 30), button.Bounds);

        session.Transactions.Redo();
        Assert.Same(panel, session.FindParent(button));
    }

    [Fact]
    public void MoveResizeAndRepeatedDragValuesCoalesceIntoOneUndoUnit()
    {
        using var session = CreateSession(out var button);
        using (var transaction = session.Transactions.Begin("Move button1"))
        {
            for (var index = 1; index <= 100; index++)
                session.SetNodeBounds(button, new DesignBounds(10 + index, 10 + index, 100 + index, 30 + index));
            transaction.Commit();
        }

        Assert.Equal("Move button1", session.Transactions.UndoDescription);
        session.Transactions.Undo();
        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
        Assert.False(session.Transactions.CanUndo);
        session.Transactions.Redo();
        Assert.Equal(new DesignBounds(110, 110, 200, 130), button.Bounds);
    }

    [Fact]
    public void RenameUndoRedoRestoresGeneratedFieldIdentity()
    {
        using var session = CreateSession(out var button);

        session.SetNodeName(button, "saveButton");
        Assert.Contains("saveButton", new CSharpDesignerGenerator().Generate(session.Document).Code);
        session.Transactions.Undo();
        Assert.Equal("button1", button.Name);
        session.Transactions.Redo();
        Assert.Equal("saveButton", button.Name);
    }

    [Fact]
    public void CollectionReplacementUndoRedoPreservesOrderAndItems()
    {
        var document = CreateDocument();
        var panel = document.Controls[0];
        panel.TypeName = "Panel";
        var first = panel.Children.AddNode("Label", "first", new DesignBounds(1, 1, 40, 20));
        var second = panel.Children.AddNode("Label", "second", new DesignBounds(1, 25, 40, 20));
        var third = new DesignControlNode { TypeName = "Button", Name = "third", Bounds = new DesignBounds(1, 50, 50, 25) };
        using var session = CreateSession(document);

        session.ReplaceChildren(panel, [second, third, first], "Edit collection");
        Assert.Equal([second, third, first], panel.Children);
        session.Transactions.Undo();
        Assert.Equal([first, second], panel.Children);
        session.Transactions.Redo();
        Assert.Equal([second, third, first], panel.Children);
    }

    [Fact]
    public void ComplexEditorCancelRollsBackWithoutHistory()
    {
        using var session = CreateSession(out var button);
        using var transaction = session.Transactions.Begin("Edit Interaction Effects");
        var snapshot = DesignerModelMutationSnapshot.CaptureNode(button);
        button.Properties["InteractionEffects"] = DesignPropertyValue.FromString("temporary");
        snapshot.RecordChanges(session.Transactions);

        transaction.Rollback();

        Assert.False(button.Properties.ContainsKey("InteractionEffects"));
        Assert.False(session.Transactions.CanUndo);
    }

    [Fact]
    public void ComplexEditorOkCreatesOneAtomicHistoryItem()
    {
        using var session = CreateSession(out var button);
        using (var transaction = session.Transactions.Begin("Edit Path Geometry"))
        {
            var snapshot = DesignerModelMutationSnapshot.CaptureNode(button);
            button.Properties["Data"] = DesignPropertyValue.FromStructuredObject(
                "PathGeometry",
                new Dictionary<string, DesignPropertyValue>
                {
                    ["FigureCount"] = DesignPropertyValue.FromInt32(1),
                    ["Figure0"] = DesignPropertyValue.FromStructuredObject("PathFigure",
                        new Dictionary<string, DesignPropertyValue> { ["SegmentCount"] = DesignPropertyValue.FromInt32(0) })
                });
            snapshot.RecordChanges(session.Transactions);
            transaction.Commit();
        }

        Assert.Equal("Edit Path Geometry", session.Transactions.UndoDescription);
        session.Transactions.Undo();
        Assert.False(button.Properties.ContainsKey("Data"));
    }

    [Fact]
    public void NewCommitAfterUndoClearsRedo()
    {
        using var session = CreateSession(out var button);
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("One"));
        session.Transactions.Undo();
        Assert.True(session.Transactions.CanRedo);

        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Two"));

        Assert.False(session.Transactions.CanRedo);
        Assert.Equal("Two", button.Properties["Text"].GetString());
    }

    [Fact]
    public void SaveMarkerTracksUndoBeforeAndRedoBackToSavedRevision()
    {
        using var session = CreateSession(out var button);
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Saved"));
        session.MarkSaved();
        Assert.False(session.IsDirty);

        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Later"));
        Assert.True(session.IsDirty);
        session.Transactions.Undo();
        Assert.False(session.IsDirty);
        session.Transactions.Undo();
        Assert.True(session.IsDirty);
        session.Transactions.Redo();
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void MoveSaveMoveUndoReturnsExactlyToSavedBoundsAndCleanState()
    {
        using var session = CreateSession(out var button);
        var savedBounds = new DesignBounds(30, 35, 100, 30);
        session.SetNodeBounds(button, savedBounds);
        session.MarkSaved();
        session.SetNodeBounds(button, new DesignBounds(80, 95, 100, 30));

        Assert.True(session.IsDirty);
        Assert.True(session.Transactions.Undo());

        Assert.Equal(savedBounds, button.Bounds);
        Assert.False(session.IsDirty);
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);
    }

    [Fact]
    public void ClearHistoryReleasesUndoRedoAndPreservesDirtyState()
    {
        using var session = CreateSession(out var button);
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Changed"));

        session.Transactions.ClearHistory();

        Assert.False(session.Transactions.CanUndo);
        Assert.False(session.Transactions.CanRedo);
        Assert.True(session.IsDirty);
    }

    [Fact]
    public void HistoryLimitDropsOldestEntriesAndKeepsEvictedSaveMarkerDirty()
    {
        using var session = CreateSession(out var button);
        session.Transactions.HistoryLimit = 2;

        for (var index = 1; index <= 3; index++)
            session.SetPropertyValue(button, "Value", DesignPropertyValue.FromInt32(index));

        Assert.True(session.Transactions.Undo());
        Assert.True(session.Transactions.Undo());
        Assert.False(session.Transactions.Undo());
        Assert.True(session.IsDirty);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(500)]
    public void HistoryLimitRetainsExactlyTheConfiguredNumberOfLatestEntries(int limit)
    {
        using var session = CreateSession(out var button, historyLimit: limit);

        for (var index = 1; index <= limit + 1; index++)
            session.SetPropertyValue(button, "LimitedValue", DesignPropertyValue.FromInt32(index));

        var undoCount = 0;
        while (session.Transactions.Undo())
            undoCount++;

        Assert.Equal(limit, undoCount);
        Assert.True(session.IsDirty);
    }

    [Fact]
    public void RuntimeHistoryLimitReductionEvictsOldEntriesAndAnUnreachableSaveMarkerStaysDirty()
    {
        using var session = CreateSession(out var button, historyLimit: 4);
        session.SetPropertyValue(button, "Value", DesignPropertyValue.FromInt32(1));
        session.MarkSaved();
        session.SetPropertyValue(button, "Value", DesignPropertyValue.FromInt32(2));
        session.SetPropertyValue(button, "Value", DesignPropertyValue.FromInt32(3));
        session.SetPropertyValue(button, "Value", DesignPropertyValue.FromInt32(4));

        session.Transactions.HistoryLimit = 1;

        Assert.True(session.Transactions.Undo());
        Assert.False(session.Transactions.Undo());
        Assert.True(session.IsDirty);
    }

    [Fact]
    public void SaveUndoThenNewEditClearsRedoAndRemainsDirty()
    {
        using var session = CreateSession(out var button);
        session.SetPropertyValue(button, "Value", DesignPropertyValue.FromInt32(1));
        session.MarkSaved();

        Assert.True(session.Transactions.Undo());
        session.SetPropertyValue(button, "Value", DesignPropertyValue.FromInt32(2));

        Assert.False(session.Transactions.CanRedo);
        Assert.True(session.IsDirty);
        Assert.Equal(2, button.Properties["Value"].Value);
    }

    [Fact]
    public void ReplayObserverMutationAppliesWithoutCreatingHistory()
    {
        using var session = CreateSession(out var button);
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Changed"));
        var appliedDerivedState = false;
        session.DocumentChanged += (_, _) =>
        {
            if (session.Transactions.ReplayMode == DesignerHistoryReplayMode.Undoing && !appliedDerivedState)
            {
                appliedDerivedState = true;
                session.SetPropertyValue(button, "Derived", DesignPropertyValue.FromBoolean(true));
            }
        };

        session.Transactions.Undo();

        Assert.True(button.Properties["Derived"].Value is true);
        Assert.False(session.Transactions.CanUndo);
        Assert.True(session.Transactions.CanRedo);
    }

    [Fact]
    public void ExceptionDisposalRollsBackEarlierChanges()
    {
        using var session = CreateSession(out var button);

        Assert.Throws<ExpectedDesignerException>(() => MutateAndThrow(session, button));

        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
        Assert.False(session.Transactions.CanUndo);
    }

    [Fact]
    public void CommitObserverExceptionLeavesCompletedHistoryUsable()
    {
        using var session = CreateSession(out var button);
        session.Transactions.TransactionCommitted += ThrowExpectedDesignerException;

        Assert.Throws<ExpectedDesignerException>(() =>
            session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Committed")));

        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);
        Assert.True(session.Transactions.CanUndo);
        session.Transactions.TransactionCommitted -= ThrowExpectedDesignerException;
        Assert.True(session.Transactions.Undo());
        Assert.False(button.Properties.ContainsKey("Text"));
    }

    [Fact]
    public void RollbackObserverExceptionRestoresStateAndReplayMode()
    {
        using var session = CreateSession(out var button);
        var transaction = session.Transactions.Begin("Cancelled edit");
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Temporary"));
        session.Transactions.TransactionRolledBack += ThrowExpectedDesignerException;

        Assert.Throws<ExpectedDesignerException>(transaction.Rollback);

        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);
        Assert.False(session.Transactions.CanUndo);
        transaction.Dispose();
    }

    [Fact]
    public void SelectionObserverExceptionDuringUndoLeavesModelAndStacksConsistent()
    {
        using var session = CreateSession(out var button);
        session.SelectNode(button);
        session.DeleteNode(button);
        session.SelectionChanged += ThrowExpectedDesignerException;

        Assert.Throws<ExpectedDesignerException>(() => session.Transactions.Undo());

        Assert.Same(button, Assert.Single(session.Document.Controls));
        Assert.Same(button, session.SelectedNode);
        Assert.False(session.Transactions.CanUndo);
        Assert.True(session.Transactions.CanRedo);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);

        session.SelectionChanged -= ThrowExpectedDesignerException;
        Assert.True(session.Transactions.Redo());
        Assert.Empty(session.Document.Controls);
    }

    [Fact]
    public void HistoryObserverExceptionDuringUndoLeavesCompletedStacksUsable()
    {
        using var session = CreateSession(out var button);
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Changed"));
        session.Transactions.UndoPerformed += ThrowExpectedDesignerException;

        Assert.Throws<ExpectedDesignerException>(() => session.Transactions.Undo());

        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.False(session.Transactions.CanUndo);
        Assert.True(session.Transactions.CanRedo);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);

        session.Transactions.UndoPerformed -= ThrowExpectedDesignerException;
        Assert.True(session.Transactions.Redo());
        Assert.Equal("Changed", button.Properties["Text"].GetString());
    }

    [Fact]
    public void SelectionObserverExceptionDuringRollbackCompletesFrameAndAllowsNextEdit()
    {
        using var session = CreateSession(out var button);
        var transaction = session.Transactions.Begin("Add then cancel");
        var added = session.AddControl("Label");
        session.SelectionChanged += ThrowExpectedDesignerException;

        Assert.Throws<ExpectedDesignerException>(transaction.Rollback);

        Assert.DoesNotContain(added, session.Document.Controls);
        Assert.Null(session.SelectedNode);
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);
        transaction.Dispose();

        session.SelectionChanged -= ThrowExpectedDesignerException;
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Next edit"));
        Assert.True(session.Transactions.CanUndo);
    }

    [Fact]
    public void DeleteUndoRestoresDeletedSelectionAndRedoRestoresParentSelection()
    {
        var document = CreateDocument();
        var panel = document.Controls[0];
        var button = panel.Children.AddNode("Button", "nested", new DesignBounds(1, 1, 60, 24));
        using var session = CreateSession(document);
        session.SelectNode(button);

        session.DeleteNode(button);
        Assert.Same(panel, session.SelectedNode);
        session.Transactions.Undo();
        Assert.Same(button, session.SelectedNode);
        session.Transactions.Redo();
        Assert.Same(panel, session.SelectedNode);
    }

    [Theory]
    [InlineData(DesignRootKind.Form)]
    [InlineData(DesignRootKind.UserControl)]
    public void FormAndUserControlRootsShareTheSameHistoryBehavior(DesignRootKind rootKind)
    {
        var document = CreateDocument();
        document.RootKind = rootKind;
        using var session = CreateSession(document);

        session.ResizeDesignRoot(new DesignSize(900, 700));
        session.Transactions.Undo();

        Assert.Equal(new DesignSize(800, 600), document.Size);
    }

    [Fact]
    public void RootResizeUndoRestoresAnchorDerivedDescendantBounds()
    {
        using var session = CreateSession(out var button);
        button.Properties["Anchor"] = DesignPropertyValue.FromEnum(
            typeof(AnchorStyles).FullName!,
            (AnchorStyles.Right | AnchorStyles.Bottom).ToString());
        var originalBounds = button.Bounds;

        session.ResizeDesignRoot(new DesignSize(900, 700));
        Assert.NotEqual(originalBounds, button.Bounds);

        session.Transactions.Undo();
        Assert.Equal(new DesignSize(800, 600), session.Document.Size);
        Assert.Equal(originalBounds, button.Bounds);
    }

    [Fact]
    public void NestedProjectUserControlRemainsAtomicDuringPropertyReplay()
    {
        var document = CreateDocument();
        var custom = document.Controls.AddNode("Example.CustomPanel", "customPanel1", new DesignBounds(100, 100, 200, 120));
        custom.Children.AddNode("Button", "internalButton", new DesignBounds(5, 5, 80, 25));
        using var session = CreateSession(document);

        session.SetPropertyValue(custom, "Padding", DesignPropertyValue.FromInt32(12));
        session.Transactions.Undo();
        session.Transactions.Redo();

        Assert.Single(custom.Children);
        Assert.Equal(12, custom.Properties["Padding"].Value);
    }

    [Fact]
    public void SerializationAndCodeGenerationAreDeterministicAcrossUndoRedo()
    {
        using var session = CreateSession(out var button);
        var serializer = DesignDocumentSerializer.Default;
        var generator = new CSharpDesignerGenerator();
        var beforeJson = serializer.Serialize(session.Document);
        var beforeCode = generator.Generate(session.Document).Code;

        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Changed"));
        var afterJson = serializer.Serialize(session.Document);
        var afterCode = generator.Generate(session.Document).Code;
        session.Transactions.Undo();
        Assert.Equal(beforeJson, serializer.Serialize(session.Document));
        Assert.Equal(beforeCode, generator.Generate(session.Document).Code);
        session.Transactions.Redo();
        Assert.Equal(afterJson, serializer.Serialize(session.Document));
        Assert.Equal(afterCode, generator.Generate(session.Document).Code);
    }

    [Fact]
    public void ReverseParsedDocumentLoadsWithEmptyCleanHistory()
    {
        var source = new CSharpDesignerGenerator().Generate(CreateDocument()).Code;
        var parseResult = new CSharpDesignerParser().Parse(source);
        Assert.True(parseResult.Success);
        using var session = new DesignerSession();

        session.LoadDocument(Assert.IsType<DesignDocument>(parseResult.Document));

        Assert.False(session.Transactions.CanUndo);
        Assert.False(session.Transactions.CanRedo);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void ReverseImportReplacementIsOneUndoableDocumentChange()
    {
        var original = CreateDocument();
        var imported = CreateDocument();
        imported.FormName = "ImportedForm";
        imported.Controls.Clear();
        using var session = CreateSession(original);

        session.ReplaceDocument(imported, "Import designer code");
        Assert.Same(imported, session.Document);
        session.Transactions.Undo();
        Assert.Same(original, session.Document);
        session.Transactions.Redo();
        Assert.Same(imported, session.Document);
    }

    [Fact]
    public void ReverseReplacementSelectionObserverFailureRestoresDocumentAtomically()
    {
        var original = CreateDocument();
        var imported = CreateDocument();
        imported.FormName = "ImportedForm";
        using var session = CreateSession(original);
        var originalSelection = original.Controls[0];
        session.SelectNode(originalSelection);
        session.Host.Selection.SelectionChanged += ThrowExpectedDesignerException;

        Assert.Throws<ExpectedDesignerException>(() =>
            session.ReplaceDocument(imported, "Import designer code"));

        Assert.Same(original, session.Document);
        Assert.Same(originalSelection, session.SelectedNode);
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.False(session.Transactions.CanUndo);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);

        session.Host.Selection.SelectionChanged -= ThrowExpectedDesignerException;
    }

    [Fact]
    public void DirectSelectionObserverFailureDuringReplacementUndoKeepsActiveDocumentSynchronized()
    {
        var original = CreateDocument();
        var imported = CreateDocument();
        imported.FormName = "ImportedForm";
        using var session = CreateSession(original);
        session.SelectNode(original.Controls[0]);
        session.ReplaceDocument(imported, "Import designer code");
        session.Host.Selection.SelectionChanged += ThrowExpectedDesignerException;

        Assert.Throws<ExpectedDesignerException>(() => session.Transactions.Undo());

        Assert.Same(original, session.Document);
        Assert.False(session.Transactions.CanUndo);
        Assert.True(session.Transactions.CanRedo);
        session.Host.Selection.SelectionChanged -= ThrowExpectedDesignerException;

        var second = CreateDocument();
        second.ClassName = "SecondForm";
        session.OpenDocument(second, "SecondForm.mfdesign");
        session.SwitchDocument(0);
        Assert.Same(original, session.Document);
    }

    [Fact]
    public void ActiveTransactionRejectsUndoRedoAndDocumentSwitch()
    {
        using var session = CreateSession(out var button);
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Existing history"));
        using var transaction = session.Transactions.Begin("Active edit");

        Assert.False(session.Transactions.CanUndo);
        Assert.False(session.Transactions.CanRedo);
        Assert.Throws<InvalidOperationException>(() => session.Transactions.Undo());
        Assert.Throws<InvalidOperationException>(() => session.Transactions.Redo());
        Assert.Throws<InvalidOperationException>(() => session.LoadDocument(CreateDocument()));
    }

    [Fact]
    public void EmptyTransactionRestoresCommandAvailabilityNotification()
    {
        using var session = CreateSession(out var button);
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Existing history"));
        var notifications = 0;
        session.Transactions.HistoryChanged += (_, _) => notifications++;

        using (var transaction = session.Transactions.Begin("No-op edit"))
        {
            Assert.False(session.Transactions.CanUndo);
            transaction.Commit();
        }

        Assert.True(session.Transactions.CanUndo);
        Assert.Equal(2, notifications);
    }

    [Fact]
    public void OpenDocumentsKeepIndependentHistoryAndSavedRevisions()
    {
        var first = CreateDocument();
        var second = CreateDocument();
        second.ClassName = "SecondForm";
        using var session = CreateSession(first);
        session.SetPropertyValue(first.Controls[0], "Text", DesignPropertyValue.FromString("First"));

        session.OpenDocument(second, "SecondForm.mfdesign");
        session.SetPropertyValue(second.Controls[0], "Text", DesignPropertyValue.FromString("Second"));
        session.MarkSaved();
        Assert.False(session.IsDirty);

        session.SwitchDocument(0);
        Assert.True(session.IsDirty);
        Assert.Equal("Change Text", session.Transactions.UndoDescription);
        session.Transactions.Undo();
        Assert.False(first.Controls[0].Properties.ContainsKey("Text"));

        session.SwitchDocument(1);
        Assert.False(session.IsDirty);
        Assert.Equal("Change Text", session.Transactions.UndoDescription);
    }

    [Fact]
    public void InvalidPropertyGridValueLeavesModelAndHistoryUnchanged()
    {
        using var session = CreateSession(out var button);
        session.SelectNode(button);
        var state = new DesignerPropertyGridState(session);
        var width = FindProperty(state.Properties, "Width");
        state.SelectRow(new DesignerPropertyGridRow(width));

        Assert.False(state.CommitSelectedValue("0"));
        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
        Assert.False(session.Transactions.CanUndo);
    }

    [Fact]
    public void TransactionManagerRejectsWrongThreadMutation()
    {
        using var session = CreateSession(out _);
        Exception? exception = null;
        // A Task.Run worker can reuse the creating pool thread after an await yields it,
        // and the continuation can dispose the session on a different thread. An explicit
        // worker proves wrong-thread rejection while keeping cleanup on the owning thread.
        var worker = new Thread(() => exception = Record.Exception(() => session.Transactions.Begin("Wrong thread"))) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(5)), "The wrong-thread probe did not complete.");
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void SessionDisposeReleasesSubtreeRetainedOnlyByDeleteHistory()
    {
        var retainedSubtree = CreateDisposedHistoryWeakReference();

        ForceFullCollection();

        Assert.False(retainedSubtree.IsAlive);
    }

    [Fact]
    public void ClearHistoryReleasesSelectedDeletedSubtree()
    {
        var (session, retainedSubtree) = CreateClearedHistoryWeakReference();

        ForceFullCollection();

        Assert.False(retainedSubtree.IsAlive);
        GC.KeepAlive(session);
        session.Dispose();
    }

    [Fact]
    public void HistoryLimitEvictionReleasesSelectedDeletedSubtree()
    {
        var (session, retainedSubtree) = CreateEvictedHistoryWeakReference();

        ForceFullCollection();

        Assert.False(retainedSubtree.IsAlive);
        GC.KeepAlive(session);
        session.Dispose();
    }

    [Fact]
    public void DocumentCloseReleasesSelectedDeletedSubtree()
    {
        var (session, retainedSubtree) = CreateClosedDocumentHistoryWeakReference();

        ForceFullCollection();

        Assert.False(retainedSubtree.IsAlive);
        GC.KeepAlive(session);
        session.Dispose();
    }

    [Fact]
    public void SessionDisposeRollsBackActiveTransactionAndClearsHistory()
    {
        var session = CreateSession(out var button);
        var transaction = session.Transactions.Begin("Interrupted edit");
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Temporary"));

        session.Dispose();

        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.False(session.Transactions.CanUndo);
        transaction.Dispose();
    }

    [Fact]
    public void SessionDisposeCompletesCleanupWhenRollbackObserverThrows()
    {
        var session = CreateSession(out var button);
        var transaction = session.Transactions.Begin("Interrupted edit");
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Temporary"));
        session.Transactions.TransactionRolledBack += ThrowExpectedDesignerException;

        Assert.Throws<ExpectedDesignerException>(session.Dispose);

        Assert.False(button.Properties.ContainsKey("Text"));
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.False(session.Transactions.CanUndo);
        transaction.Dispose();
        session.Dispose();
    }

    [Fact]
    public void GestureCommitObserverFailureClearsCaptureAndPreventsUntrackedContinuation()
    {
        var document = CreateDocument();
        document.RootKind = DesignRootKind.UserControl;
        using var session = CreateSession(document);
        session.SelectForm();
        var surface = new Panel { Width = 1000, Height = 800 };
        var mapper = new DesignerCoordinateMapper();
        var view = mapper.GetView(session, surface.Width, surface.Height);
        var controller = new DesignerMouseController(session);
        session.Transactions.TransactionCommitted += ThrowExpectedDesignerException;

        controller.HandleMouseDown(surface, MouseAt(view.FormX + view.FormWidth, view.FormY + view.FormHeight));
        controller.HandleMouseMove(surface, MouseAt(view.FormX + view.FormWidth + 20, view.FormY + view.FormHeight + 10));
        Assert.Throws<ExpectedDesignerException>(() =>
            controller.HandleMouseUp(surface, MouseAt(view.FormX + view.FormWidth + 20, view.FormY + view.FormHeight + 10)));

        session.Transactions.TransactionCommitted -= ThrowExpectedDesignerException;
        var committedSize = session.Document.Size;
        controller.HandleMouseMove(surface, MouseAt(view.FormX + view.FormWidth + 80, view.FormY + view.FormHeight + 60));

        Assert.Equal(committedSize, session.Document.Size);
        Assert.False(surface.Capture);
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.True(session.Transactions.CanUndo);
    }

    [Fact]
    public void UndoThenCaptureLossRollsBackOnlyCurrentDragAndLeavesHistoryPositionUnchanged()
    {
        using var session = CreateSession(out var button);
        session.SelectNode(button);
        var surface = new DesignerSurface(session) { Width = 1000, Height = 800 };
        var controller = surface.MouseController;
        var view = new DesignerCoordinateMapper().GetView(session, surface.Width, surface.Height);
        var startX = view.ClientX + button.Bounds.X + 10;
        var startY = view.ClientY + button.Bounds.Y + 10;

        controller.HandleMouseDown(surface, MouseAt(startX, startY));
        controller.HandleMouseMove(surface, MouseAt(startX + 30, startY + 20));
        controller.HandleMouseUp(surface, MouseAt(startX + 30, startY + 20));
        var committedBounds = button.Bounds;

        Assert.NotEqual(new DesignBounds(10, 10, 100, 30), committedBounds);
        Assert.True(session.Transactions.Undo());
        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);
        Assert.False(surface.Capture);
        Assert.Equal(0, session.CurrentHistory.UndoCount);
        Assert.Equal(1, session.CurrentHistory.RedoCount);

        controller.HandleMouseDown(surface, MouseAt(startX, startY));
        controller.HandleMouseMove(surface, MouseAt(startX + 18, startY + 12));

        Assert.True(controller.HasActiveOperation);
        Assert.True(session.Transactions.HasActiveTransaction);
        Assert.True(surface.Capture);
        Assert.NotEqual(new DesignBounds(10, 10, 100, 30), button.Bounds);

        surface.CancelPointerInteraction();

        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
        Assert.False(controller.HasActiveOperation);
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);
        Assert.False(surface.Capture);
        Assert.Equal(0, session.CurrentHistory.UndoCount);
        Assert.Equal(1, session.CurrentHistory.RedoCount);

        controller.HandleMouseDown(surface, MouseAt(0, 0));

        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
        Assert.Equal(0, session.CurrentHistory.UndoCount);
        Assert.Equal(1, session.CurrentHistory.RedoCount);
    }

    [Fact]
    public void DragOutsideSurfaceMouseUpCommitsOnceAndReleasesCapture()
    {
        using var session = CreateSession(out var button);
        session.SelectNode(button);
        var surface = new DesignerSurface(session) { Width = 1000, Height = 800 };
        var controller = surface.MouseController;
        var view = new DesignerCoordinateMapper().GetView(session, surface.Width, surface.Height);
        var startX = view.ClientX + button.Bounds.X + 10;
        var startY = view.ClientY + button.Bounds.Y + 10;
        var outsideX = view.ClientX - 25;
        var outsideY = view.ClientY - 20;

        controller.HandleMouseDown(surface, MouseAt(startX, startY));
        controller.HandleMouseMove(surface, MouseAt(outsideX, outsideY));
        controller.HandleMouseUp(surface, MouseAt(outsideX, outsideY));
        var committedBounds = button.Bounds;

        Assert.NotEqual(new DesignBounds(10, 10, 100, 30), committedBounds);
        Assert.False(controller.HasActiveOperation);
        Assert.False(session.Transactions.HasActiveTransaction);
        Assert.Equal(DesignerHistoryReplayMode.Idle, session.Transactions.ReplayMode);
        Assert.False(surface.Capture);
        Assert.Equal(1, session.CurrentHistory.UndoCount);
        Assert.Equal(0, session.CurrentHistory.RedoCount);

        Assert.True(session.Transactions.Undo());
        Assert.Equal(new DesignBounds(10, 10, 100, 30), button.Bounds);
    }

    [Fact]
    public void FormEditingScenarioUndoAllRedoAllRestoresExactTree()
    {
        using var session = CreateEmptySession();
        var serializer = DesignDocumentSerializer.Default;
        var initial = serializer.Serialize(session.Document);
        var panel = session.AddControl("Panel");
        session.SelectNode(panel);
        var textBox = session.AddControl("TextBox");
        session.SetPropertyValue(panel, "Padding", DesignPropertyValue.FromString("8, 8, 8, 8"));
        session.SetNodeBounds(textBox, new DesignBounds(20, 24, 180, 36));
        var final = serializer.Serialize(session.Document);

        for (var index = 0; index < 4; index++)
            Assert.True(session.Transactions.Undo());
        Assert.Equal(initial, serializer.Serialize(session.Document));

        for (var index = 0; index < 4; index++)
            Assert.True(session.Transactions.Redo());
        Assert.Equal(final, serializer.Serialize(session.Document));
    }

    [Fact]
    public void CustomUserControlScenarioUndoReturnsToSavedRevision()
    {
        var document = CreateDocument();
        document.RootKind = DesignRootKind.UserControl;
        var custom = document.Controls.AddNode("Example.AddressEditor", "addressEditor1", new DesignBounds(80, 80, 260, 140));
        var nested = custom.Children.AddNode("TextBox", "streetTextBox", new DesignBounds(10, 10, 180, 30));
        using var session = CreateSession(document);
        session.SetPropertyValue(nested, "Text", DesignPropertyValue.FromString("Saved street"));
        session.MarkSaved();
        session.SetPropertyValue(nested, "Margin", DesignPropertyValue.FromString("6, 6, 6, 6"));

        Assert.True(session.IsDirty);
        session.Transactions.Undo();
        Assert.False(session.IsDirty);
        Assert.Equal("Saved street", nested.Properties["Text"].GetString());
    }

    [Fact]
    public void PointsEditorScenarioCancelThenCommitIsOneUndoUnit()
    {
        using var session = CreateSession(out var button);
        using (var cancelled = session.Transactions.Begin("Edit Points"))
        {
            var snapshot = DesignerModelMutationSnapshot.CaptureNode(button);
            button.Properties["Points"] = DesignPropertyValue.FromString("0,0;10,10");
            snapshot.RecordChanges(session.Transactions);
            cancelled.Rollback();
        }

        Assert.False(session.Transactions.CanUndo);
        session.SetPropertyValue(button, "Points", DesignPropertyValue.FromString("0,0;20,20"));
        var committed = DesignDocumentSerializer.Default.Serialize(session.Document);
        session.Transactions.Undo();
        Assert.False(button.Properties.ContainsKey("Points"));
        session.Transactions.Redo();
        Assert.Equal(committed, DesignDocumentSerializer.Default.Serialize(session.Document));
    }

    [Fact]
    public void DeterministicStressUndoAllRedoAllRestoresExactSnapshots()
    {
        using var session = CreateSession(out var button, historyLimit: 1200);
        var serializer = DesignDocumentSerializer.Default;
        var initial = serializer.Serialize(session.Document);

        for (var index = 0; index < 1000; index++)
        {
            session.SetPropertyValue(button, "StressValue", DesignPropertyValue.FromInt32(index));
            if (index % 25 == 0)
                session.SetNodeBounds(button, new DesignBounds(10 + index / 25, 10, 100, 30));
        }

        var final = serializer.Serialize(session.Document);
        var undoCount = 0;
        while (session.Transactions.Undo())
            undoCount++;
        Assert.Equal(1039, undoCount);
        Assert.Equal(initial, serializer.Serialize(session.Document));

        var redoCount = 0;
        while (session.Transactions.Redo())
            redoCount++;
        Assert.Equal(1039, redoCount);
        Assert.Equal(final, serializer.Serialize(session.Document));
    }

    private static DesignerSession CreateEmptySession(int historyLimit = 500)
        => CreateSession(new DesignDocument
        {
            Namespace = "Example",
            ClassName = "MainForm",
            FormName = "mainForm",
            Size = new DesignSize(800, 600)
        }, historyLimit);

    private static DesignerSession CreateSession(out DesignControlNode button, int historyLimit = 500)
    {
        var document = CreateDocument();
        button = document.Controls[0];
        return CreateSession(document, historyLimit);
    }

    private static DesignerSession CreateSession(DesignDocument document, int historyLimit = 500)
    {
        var session = new DesignerSession(
            null,
            ModernFormsNext.Designer.Surface.DesignerControlRenderMode.Runtime,
            historyLimit);
        session.LoadDocument(document);
        return session;
    }

    private static DesignDocument CreateDocument()
    {
        var document = new DesignDocument
        {
            Namespace = "Example",
            ClassName = "MainForm",
            FormName = "mainForm",
            Size = new DesignSize(800, 600)
        };
        document.Controls.AddNode("Button", "button1", new DesignBounds(10, 10, 100, 30));
        return document;
    }

    private static DesignerPropertyDescriptor FindProperty(
        IEnumerable<DesignerPropertyDescriptor> properties,
        string identity)
    {
        foreach (var property in properties)
        {
            if (string.Equals(property.Identity, identity, StringComparison.Ordinal))
                return property;

            var nested = FindPropertyOrDefault(property.Children, identity);
            if (nested is not null)
                return nested;
        }

        throw new InvalidOperationException($"Designer property '{identity}' was not found.");
    }

    private static DesignerPropertyDescriptor? FindPropertyOrDefault(
        IEnumerable<DesignerPropertyDescriptor> properties,
        string identity)
    {
        foreach (var property in properties)
        {
            if (string.Equals(property.Identity, identity, StringComparison.Ordinal))
                return property;
            var nested = FindPropertyOrDefault(property.Children, identity);
            if (nested is not null)
                return nested;
        }

        return null;
    }

    private static void MutateAndThrow(DesignerSession session, DesignControlNode button)
    {
        using var transaction = session.Transactions.Begin("Failing transaction");
        session.SetPropertyValue(button, "Text", DesignPropertyValue.FromString("Temporary"));
        session.SetNodeBounds(button, new DesignBounds(80, 80, 200, 50));
        throw new ExpectedDesignerException();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateDisposedHistoryWeakReference()
    {
        var document = CreateDocument();
        var panel = document.Controls[0];
        panel.TypeName = "Panel";
        panel.Children.AddNode("Button", "nested", new DesignBounds(1, 1, 50, 20));
        var reference = new WeakReference(panel);
        var session = CreateSession(document);
        session.SelectNode(panel);
        session.DeleteNode(panel);
        session.Dispose();
        return reference;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (DesignerSession Session, WeakReference Reference) CreateClearedHistoryWeakReference()
    {
        var document = CreateDocument();
        var panel = document.Controls[0];
        panel.TypeName = "Panel";
        panel.Children.AddNode("Button", "nested", new DesignBounds(1, 1, 50, 20));
        var reference = new WeakReference(panel);
        var session = CreateSession(document);
        session.SelectNode(panel);
        session.DeleteNode(panel);
        session.Transactions.ClearHistory();
        return (session, reference);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (DesignerSession Session, WeakReference Reference) CreateEvictedHistoryWeakReference()
    {
        var document = CreateDocument();
        var panel = document.Controls[0];
        panel.TypeName = "Panel";
        panel.Children.AddNode("Button", "nested", new DesignBounds(1, 1, 50, 20));
        var reference = new WeakReference(panel);
        var session = CreateSession(document, historyLimit: 1);
        session.SelectNode(panel);
        session.DeleteNode(panel);
        session.AddControl("Label");
        return (session, reference);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (DesignerSession Session, WeakReference Reference) CreateClosedDocumentHistoryWeakReference()
    {
        var document = CreateDocument();
        var panel = document.Controls[0];
        panel.TypeName = "Panel";
        panel.Children.AddNode("Button", "nested", new DesignBounds(1, 1, 50, 20));
        var reference = new WeakReference(panel);
        var session = CreateSession(document);
        session.SelectNode(panel);
        session.DeleteNode(panel);
        var second = CreateDocument();
        second.ClassName = "SecondForm";
        session.OpenDocument(second, "SecondForm.mfdesign");
        session.CloseDocument(0);
        return (session, reference);
    }

    private static void ForceFullCollection()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }

    private static void ThrowExpectedDesignerException(object? sender, DesignerHistoryEventArgs e)
        => throw new ExpectedDesignerException();

    private static void ThrowExpectedDesignerException(object? sender, EventArgs e)
        => throw new ExpectedDesignerException();

    private static MouseEventArgs MouseAt(int x, int y)
        => new(MouseButtons.Left, clicks: 1, x, y, System.Drawing.Point.Empty);

    private sealed class DelegatingDesignerChange(Action apply, Action revert) : IDesignerChange
    {
        public bool IsEmpty => false;

        public void Apply() => apply();

        public void Revert() => revert();

        public bool TryMerge(IDesignerChange subsequentChange) => false;
    }

    private sealed class ExpectedDesignerException : Exception;
}

internal static class DesignerTransactionTestCollectionExtensions
{
    public static DesignControlNode AddNode(
        this DesignControlCollection collection,
        string typeName,
        string name,
        DesignBounds bounds)
    {
        var node = new DesignControlNode
        {
            TypeName = typeName,
            Name = name,
            Bounds = bounds
        };
        collection.Add(node);
        return node;
    }
}
