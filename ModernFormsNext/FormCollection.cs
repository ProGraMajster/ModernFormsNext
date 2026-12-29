// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections;
using System.Collections.Generic;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext;

/// <summary>
/// Provides read-only snapshots and notifications of registered forms.
/// Use <see cref="Application.OpenForms"/> for the current application.
/// </summary>
public class FormCollection : IReadOnlyCollection<Form>
{
    private readonly List<Form> inner_list = [];
    internal static object CollectionSyncRoot = new object();

    private Queue<(EventHandler<FormMembershipChangedEventArgs> Handlers, FormMembershipChangedEventArgs Args)>? pending;

    /// <summary>Creates an empty collection independent of the application.</summary>
    public FormCollection() { }

    /// <summary>Occurs after a form joins or leaves this collection, outside the collection lock.</summary>
    /// <remarks>
    /// Subscribe and unsubscribe on the UI thread. Each change captures its subscribers at commit.
    /// Reentrant changes commit immediately and notify in FIFO order after the current subscribers.
    /// Enumeration reflects current membership, which may already include later changes.
    /// All subscribers run even on failure. The outer operation reports one failure directly or
    /// multiple failures as an <see cref="AggregateException"/> after required lifecycle cleanup.
    /// Hide, activation, repeated display, canceled closure and popups do not change membership.
    /// </remarks>
    /// <example><code>
    /// void Log(object? sender, FormMembershipChangedEventArgs e) =>
    ///     Console.WriteLine($"{e.Change}: {e.Form.Text}");
    /// Application.OpenForms.MembershipChanged += Log;
    /// try { form.Show(); }
    /// finally { Application.OpenForms.MembershipChanged -= Log; }
    /// </code></example>
    public event EventHandler<FormMembershipChangedEventArgs>? MembershipChanged;

    /// <summary>
    ///  Gets a form specified by name, if present, else returns null. If there are multiple
    ///  forms with matching names, the first form found is returned.
    /// </summary>
    /// <param name="name">The case-insensitive name, or null for no match.</param>
    /// <value>The first match, or null.</value>
    public virtual Form? this[string? name]
    {
        get
        {
            if (name is not null)
            {
                lock (CollectionSyncRoot)
                {
                    foreach (var form in inner_list)
                    {
                        if (string.Equals(form.Name, name, StringComparison.OrdinalIgnoreCase))
                            return form;
                    }
                }
            }

            return null;
        }
    }

    /// <summary>
    ///  Gets a form specified by index.
    /// </summary>
    /// <param name="index">The zero-based registration index.</param>
    /// <value>The registered form at this position.</value>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the collection.</exception>
    public virtual Form? this[int index]
    {
        get
        {
            Form? f = null;

            lock (CollectionSyncRoot)
                f = inner_list[index];

            return f;
        }
    }

    /// <summary>
    /// Gets the number of elements contained in the collection.
    /// </summary>
    /// <value>The current number of registered forms, initially zero.</value>
    public int Count
    {
        get
        {
            lock (CollectionSyncRoot)
                return inner_list.Count;
        }
    }

    internal void Add(Form form)
    {
        Dispatcher.UIThread.VerifyAccess();
        lock (CollectionSyncRoot)
        {
            if (inner_list.Contains(form)) return;
            inner_list.Add(form);
        }
        Publish(form, FormMembershipChange.Added);
    }

    /// <summary>
    ///  Used internally to check if a Form is in the FormCollection
    /// </summary>
    internal bool Contains(Form form)
    {
        var inCollection = false;

        lock (CollectionSyncRoot)
            inCollection = inner_list.Contains(form);

        return inCollection;
    }

    /// <summary>
    /// Returns an enumerator that iterates through the collection of forms.
    /// </summary>
    /// <returns>A snapshot in registration order, unaffected by subsequent membership changes.</returns>
    public IEnumerator<Form> GetEnumerator()
    {
        Form[] snapshot;

        lock (CollectionSyncRoot)
            snapshot = inner_list.ToArray();

        return ((IEnumerable<Form>)snapshot).GetEnumerator();
    }

    internal void Remove(Form form)
    {
        Dispatcher.UIThread.VerifyAccess();
        lock (CollectionSyncRoot)
        {
            if (!inner_list.Remove(form)) return;
        }
        Publish(form, FormMembershipChange.Removed);
    }

    private void Publish(Form form, FormMembershipChange change)
    {
        if (MembershipChanged is not { } handlers) return;
        var args = new FormMembershipChangedEventArgs(form, change);
        // Only the outermost UI-thread mutation drains the queue. Nested operations
        // can finish their lifecycle without reversing the order for later subscribers.
        if (pending is not null)
        {
            pending.Enqueue((handlers, args));
            return;
        }

        pending = new();
        List<Exception>? failures = null;
        try
        {
            pending.Enqueue((handlers, args));
            while (pending.TryDequeue(out var entry))
                foreach (var handler in Delegate.EnumerateInvocationList(entry.Handlers))
                {
                    try { handler(this, entry.Args); }
                    catch (Exception failure) { (failures ??= []).Add(failure); }
                }
        }
        finally { pending = null; }

        if (failures?.Count == 1)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
        if (failures is not null)
            throw new AggregateException("Form membership observers failed.", failures);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
