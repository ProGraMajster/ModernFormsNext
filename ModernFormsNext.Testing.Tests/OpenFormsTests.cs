using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class OpenFormsTests
{
    [Fact]
    public void OnlyCommittedTransitionsNotifyOutsideLockOnUiThread()
    {
        using var host = ModernFormsTestHost.Create();
        using var first = new Form();
        using var second = new Form();
        using var dialog = new Form();
        var forms = Application.OpenForms;
        int ui = Environment.CurrentManagedThreadId;
        List<(Form, FormMembershipChange, int)> events = [];
        void Observe(object? sender, FormMembershipChangedEventArgs e)
        {
            Assert.Same(forms, sender);
            Assert.Equal(ui, Environment.CurrentManagedThreadId);
            Assert.False(Monitor.IsEntered(FormCollection.CollectionSyncRoot));
            Assert.Equal(e.Change == FormMembershipChange.Added, forms.Contains(e.Form));
            events.Add((e.Form, e.Change, forms.Count));
        }
        forms.MembershipChanged += Observe;
        first.Show();
        using var snapshot = forms.GetEnumerator();
        second.Show();
        first.Hide();
        first.Show();
        first.Show();
        using var popup = new PopupWindow(first) { Size = new(120, 80) };
        popup.Show(0, 0);
        popup.Close();
        bool cancel = true;
        dialog.Closing += (_, e) => e.Cancel = cancel;
        var result = dialog.ShowDialog(first);
        dialog.Close();
        Assert.False(result.IsCompleted);
        Assert.False(Backend(first).IsEnabled);
        cancel = false;
        dialog.Close();
        Assert.True(result.IsCompletedSuccessfully);
        Assert.True(Backend(first).IsEnabled);
        second.Close();
        second.Close();
        first.Close();
        Assert.Empty(forms);
        Assert.True(snapshot.MoveNext());
        Assert.Same(first, snapshot.Current);
        Assert.False(snapshot.MoveNext());
        forms.MembershipChanged -= Observe;
        using var later = new Form();
        later.Show();
        later.Close();
        Assert.Equal(new[] {
            (first, FormMembershipChange.Added, 1), (second, FormMembershipChange.Added, 2),
            (dialog, FormMembershipChange.Added, 3), (dialog, FormMembershipChange.Removed, 2),
            (second, FormMembershipChange.Removed, 1), (first, FormMembershipChange.Removed, 0)
        }, events);
    }

    [Fact]
    public void ReentrantCloseAndShowDrainInCommitOrderWithLiveSnapshots()
    {
        using var host = ModernFormsTestHost.Create();
        using var first = new Form { Name = "first" };
        using var second = new Form { Name = "second" };
        var forms = Application.OpenForms;
        List<string> trace = [];
        first.Shown += (_, _) => trace.Add("stale Shown");
        void Later(object? sender, FormMembershipChangedEventArgs e)
        {
            trace.Add($"B {e.Change} {e.Form.Name}");
            Assert.Same(second, Assert.Single(forms));
        }
        forms.MembershipChanged += (_, e) => {
            trace.Add($"A {e.Change} {e.Form.Name}");
            if (e.Form != first || e.Change != FormMembershipChange.Added) return;
            first.Close();
            second.Show();
            forms.MembershipChanged -= Later;
        };
        forms.MembershipChanged += Later;
        first.Show();
        second.Close();
        Assert.Equal(["A Added first", "B Added first", "A Removed first", "B Removed first",
            "A Added second", "B Added second", "A Removed second"], trace);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovalIsTerminalEvenWhenObserversReenterAndFail(bool backend)
    {
        using var host = ModernFormsTestHost.Create();
        using var owner = new Form();
        using var dialog = new Form();
        owner.Show();
        int closing = 0, closed = 0, later = 0;
        dialog.Closing += (_, _) => closing++;
        dialog.Closed += (_, _) => closed++;
        var task = dialog.ShowDialog(owner);
        var error = new InvalidOperationException("remove");
        Application.OpenForms.MembershipChanged += (_, e) => {
            if (e.Form != dialog) return;
            Assert.Equal(FormMembershipChange.Removed, e.Change);
            Assert.Throws<ObjectDisposedException>(dialog.Show);
            dialog.Close();
            throw error;
        };
        Application.OpenForms.MembershipChanged += (_, e) => { if (e.Form == dialog) later++; };
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => {
            if (backend) Backend(dialog).Dispose();
            else dialog.Close();
        }));
        Assert.Equal((backend ? 0 : 1, 1, 1), (closing, closed, later));
        Assert.True(Backend(dialog).IsDisposed);
        Assert.True(task.IsCompletedSuccessfully);
        Assert.True(Backend(owner).IsEnabled);
        Assert.Same(owner, Assert.Single(Application.OpenForms));
        owner.Close();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailingModalAdditionStillReleasesOwnerAndDeliversRemoval(bool closeInside)
    {
        using var host = ModernFormsTestHost.Create();
        using var owner = new Form();
        using var dialog = new Form();
        using var editor = owner.Controls.Add(new TextBox());
        owner.Show();
        editor.Select();
        List<string> trace = [];
        dialog.Shown += (_, _) => trace.Add("stale Shown");
        Application.OpenForms.MembershipChanged += (_, e) => {
            if (e.Form != dialog) return;
            if (closeInside && e.Change == FormMembershipChange.Added) dialog.Close();
            throw new InvalidOperationException(e.Change.ToString());
        };
        Application.OpenForms.MembershipChanged += (_, e) => { if (e.Form == dialog) trace.Add(e.Change.ToString()); };
        var error = Assert.Throws<AggregateException>(() => { _ = dialog.ShowDialog(owner); });
        Assert.Equal(["Added", "Removed"], error.Flatten().InnerExceptions.Select(e => e.Message));
        Assert.Equal(["Added", "Removed"], trace);
        Assert.True(Backend(dialog).IsDisposed);
        Assert.True(Backend(owner).IsEnabled);
        Assert.NotNull(owner.TextInputClient);
        Assert.Same(owner, Assert.Single(Application.OpenForms));
        owner.Close();
    }

    [Fact]
    public void ModalCloseFromAddedCompletesOriginalTaskWithoutShown()
    {
        using var host = ModernFormsTestHost.Create();
        using var owner = new Form();
        using var dialog = new Form();
        owner.Show();
        bool shown = false;
        dialog.Shown += (_, _) => shown = true;
        Application.OpenForms.MembershipChanged += (_, e) => {
            if (e.Form == dialog && e.Change == FormMembershipChange.Added)
                dialog.DialogResult = DialogResult.OK;
        };
        var result = dialog.ShowDialog(owner);
        Assert.True(result.IsCompletedSuccessfully);
        Assert.False(shown);
        Assert.True(Backend(owner).IsEnabled);
        owner.Close();
    }

    [Fact]
    public void ModelessObserverFailurePreservesShownAndManagedDisposeAloneDoesNotUnregister()
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        List<string> trace = [];
        Application.OpenForms.MembershipChanged += (_, e) => {
            trace.Add(e.Change.ToString());
            if (e.Change == FormMembershipChange.Added) throw new InvalidOperationException("add");
        };
        form.Shown += (_, _) => trace.Add("Shown");
        Assert.Equal("add", Assert.Throws<InvalidOperationException>(form.Show).Message);
        form.Dispose();
        Assert.Same(form, Assert.Single(Application.OpenForms));
        Backend(form).Dispose();
        Assert.Empty(Application.OpenForms);
        Assert.Equal(["Added", "Shown", "Removed"], trace);
    }

    [Fact]
    public void FailedNativeShowDoesNotRegister()
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        int calls = 0;
        Application.OpenForms.MembershipChanged += (_, _) => calls++;
        var error = new InvalidOperationException("native activation");
        Backend(form).Activated += () => throw error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(form.Show));
        Assert.False(form.Visible);
        Assert.Empty(Application.OpenForms);
        Backend(form).Dispose();
        Assert.Equal(0, calls);
    }

    [Fact]
    public void ForcedOwnerRetirementRemovesCanceledChildExactlyOnce()
    {
        using var host = ModernFormsTestHost.Create();
        var owner = host.Show(new Form());
        var child = host.ShowDialog(new Form(), owner);
        child.FormRoot!.Closing += (_, e) => e.Cancel = true;
        List<Form> removed = [];
        Application.OpenForms.MembershipChanged += (_, e) => {
            Assert.Equal(FormMembershipChange.Removed, e.Change);
            Assert.Throws<ObjectDisposedException>(e.Form.Show);
            removed.Add(e.Form);
        };
        owner.Close();
        Assert.Equal([child.FormRoot!, owner.FormRoot!], removed);
        Assert.True(child.DialogCompletion!.IsCompletedSuccessfully);
        Assert.Empty(Application.OpenForms);
    }

    [Fact]
    public void FailedRemovalCannotPreventLastWindowExit()
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        int exits = 0;
        Application.OnExit += (_, _) => exits++;
        Application.OpenForms.MembershipChanged += (_, e) => {
            if (e.Change == FormMembershipChange.Removed) throw new InvalidOperationException("removed");
        };
        host.Dispatcher.Post(form.Close);
        Application.Run(form, ApplicationLifetimeMode.LastWindowClosed);
        Assert.Equal(1, exits);
        Assert.Equal("removed", Assert.Single(host.Dispatcher.UnhandledExceptions).Message);
        Assert.Empty(Application.OpenForms);
    }

    [Fact]
    public void OffThreadShowAndCloseFailBeforeMembershipChanges()
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        List<FormMembershipChange> changes = [];
        Application.OpenForms.MembershipChanged += (_, e) => changes.Add(e.Change);
        static Exception? OnWorker(Action action)
        {
            Exception? failure = null;
            var worker = new Thread(() => failure = Record.Exception(action));
            worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
            return failure;
        }

        Assert.IsType<InvalidOperationException>(OnWorker(form.Show));
        Assert.False(form.Visible);
        form.Show();
        Assert.IsType<InvalidOperationException>(OnWorker(form.Close));
        Assert.Same(form, Assert.Single(Application.OpenForms));
        form.Close();
        Assert.Equal([FormMembershipChange.Added, FormMembershipChange.Removed], changes);
    }

    [Fact]
    public void RemovalObserverCanOpenReplacementBeforeLastWindowExit()
    {
        using var host = ModernFormsTestHost.Create();
        using var first = new Form();
        using var second = new Form();
        List<string> trace = [];
        Application.OnExit += (_, _) => trace.Add("Exit");
        Application.OpenForms.MembershipChanged += (_, e) => {
            trace.Add(e.Change.ToString());
            if (e.Form == first && e.Change == FormMembershipChange.Removed) second.Show();
        };
        host.Dispatcher.Post(first.Close);
        host.Dispatcher.Post(second.Close);
        Application.Run(first, ApplicationLifetimeMode.LastWindowClosed);
        host.Dispatcher.ThrowUnhandledExceptions();
        Assert.Equal(["Added", "Removed", "Added", "Removed", "Exit"], trace);
    }

    private static HeadlessWindowImpl Backend(Form form) => Assert.IsType<HeadlessWindowImpl>(form.window);
}
