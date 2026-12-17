using ModernFormsNext.Layout;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace ModernFormsNext.DataBinding
{
    /// <summary>
    ///  Manages the collection of ModernFormsNext.BindingManagerBase
    ///  objects for a Win Form.
    /// </summary>
    [DefaultEvent(nameof(CollectionChanged))]
    public partial class BindingContext : ICollection
    {
        private readonly Dictionary<HashKey, WeakReference> _listManagers;
        private (int Gen0, int Gen1, int Gen2)? _lastCoalescedSweep;
        private bool _exposedWeakManagers;

        internal bool CoalesceClassicWeakManagerSweeps { get; set; }

        /// <summary>
        ///  Initializes a new instance of the ModernFormsNext.BindingContext class.
        /// </summary>
        [RequiresUnreferencedCode(IBindableComponent.ComponentModelTrimIncompatibilityMessage)]
        public BindingContext()
        {
            _listManagers = [];
        }

        /// <summary>
        ///  Gets the total number of ModernFormsNext.BindingManagerBases objects.
        /// </summary>
        int ICollection.Count
        {
            get
            {
                ScrubWeakRefs();
                return _listManagers.Count;
            }
        }

        /// <summary>
        ///  Copies the elements of the collection into a specified array, starting
        ///  at the collection index.
        /// </summary>
        void ICollection.CopyTo(Array ar, int index)
        {
            _exposedWeakManagers = true;
            ScrubWeakRefs();
            ((ICollection)_listManagers).CopyTo(ar, index);
        }

        /// <summary>
        ///  Gets an enumerator for the collection.
        /// </summary>
        IEnumerator IEnumerable.GetEnumerator()
        {
            _exposedWeakManagers = true;
            ScrubWeakRefs();
            return ((IDictionary)_listManagers).GetEnumerator();
        }

        /// <summary>
        ///  Gets a value indicating whether the collection is read-only.
        /// </summary>
        public bool IsReadOnly => false;

        /// <summary>
        ///  Gets a value indicating whether the collection is synchronized.
        /// </summary>
        bool ICollection.IsSynchronized => false;

        /// <summary>
        ///  Gets an object to use for synchronization (thread safety).
        /// </summary>
        object ICollection.SyncRoot => this;

        /// <summary>
        ///  Gets the ModernFormsNext.BindingManagerBase associated with the specified
        ///  data source.
        /// </summary>
        public BindingManagerBase this[object dataSource] => this[dataSource, string.Empty];

        /// <summary>
        ///  Gets the ModernFormsNext.BindingManagerBase associated with the specified
        ///  data source and data member.
        /// </summary>
        public BindingManagerBase this[object dataSource, string? dataMember]
        {
            get => EnsureListManager(dataSource, dataMember);
        }

        /// <summary>
        ///  Adds the listManager to the collection. An ArgumentNullException is thrown if this
        ///  listManager is null. An exception is thrown if a listManager to the same target
        ///  and Property as an existing listManager or if the listManager's column isn't a
        ///  valid column given this DataSource.Table's schema.
        ///  Fires the CollectionChangedEvent.
        /// </summary>
        /// <remarks>
        ///  <para>This method is obsolete and unused.</para>
        /// </remarks>
        protected internal void Add(object dataSource, BindingManagerBase listManager)
        {
            AddCore(dataSource, listManager);
            OnCollectionChanged(new CollectionChangeEventArgs(CollectionChangeAction.Add, dataSource));
        }

        /// <remarks>
        ///  <para>This method is obsolete and unused.</para>
        /// </remarks>
        protected virtual void AddCore(object dataSource, BindingManagerBase listManager)
        {
            ArgumentNullException.ThrowIfNull(dataSource);
            ArgumentNullException.ThrowIfNull(listManager);

            _listManagers[GetKey(dataSource, string.Empty)] = new WeakReference(listManager, false);
        }

        /// <summary>
        ///  Occurs when the collection has changed.
        /// </summary>
        /// <remarks>
        ///  <para>This method is obsolete and unused.</para>
        /// </remarks>
        [SRDescription(nameof(SR.collectionChangedEventDescr))]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [Browsable(false)]
        public event CollectionChangeEventHandler? CollectionChanged
        {
            add
            {
                throw new NotImplementedException();
            }
            remove
            {
            }
        }

        /// <summary>
        ///  Clears the collection of any bindings.
        ///  Fires the CollectionChangedEvent.
        /// </summary>
        /// <remarks>
        ///  <para>This method is obsolete and unused.</para>
        /// </remarks>
        protected internal void Clear()
        {
            ClearCore();
            OnCollectionChanged(new CollectionChangeEventArgs(CollectionChangeAction.Refresh, null));
        }

        /// <summary>
        ///  Clears the collection.
        /// </summary>
        /// <remarks>
        ///  <para>This method is obsolete and unused.</para>
        /// </remarks>
        protected virtual void ClearCore() => _listManagers.Clear();

        /// <summary>
        ///  Gets a value indicating whether the ModernFormsNext.BindingContext contains
        ///  the specified data source.
        /// </summary>
        public bool Contains(object dataSource) => Contains(dataSource, string.Empty);

        /// <summary>
        ///  Gets a value indicating whether the ModernFormsNext.BindingContext
        ///  contains the specified data source and data member.
        /// </summary>
        public bool Contains(object dataSource, string? dataMember)
        {
            return _listManagers.ContainsKey(GetKey(dataSource, dataMember));
        }

        private static HashKey GetKey(object dataSource, string? dataMember)
        {
            return new HashKey(dataSource, dataMember);
        }

        /// <summary>
        ///  This method is called whenever the collection changes. Overriders of this method
        ///  should call the base implementation of this method.
        /// </summary>
        protected virtual void OnCollectionChanged(CollectionChangeEventArgs ccevent)
        {
        }

        /// <summary>
        ///  Removes the given listManager from the collection.
        ///  An ArgumentNullException is thrown if this listManager is null. An ArgumentException
        ///  is thrown if this listManager doesn't belong to this collection.
        ///  The CollectionChanged event is fired if it succeeds.
        /// </summary>
        /// <remarks>
        ///  <para>This method is obsolete and unused.</para>
        /// </remarks>
        protected internal void Remove(object dataSource)
        {
            RemoveCore(dataSource);
            OnCollectionChanged(new CollectionChangeEventArgs(CollectionChangeAction.Remove, dataSource));
        }

        /// <remarks>
        ///  <para>This method is obsolete and unused.</para>
        /// </remarks>
        protected virtual void RemoveCore(object dataSource)
        {
            _listManagers.Remove(GetKey(dataSource, string.Empty));
        }

        /// <summary>
        ///  Create a suitable binding manager for the specified dataSource/dataMember combination.
        ///  - If one has already been created and cached by this BindingContext, return that
        ///  instead.
        ///  - If the data source is an ICurrencyManagerProvider, just delegate to the data
        ///  source.
        /// </summary>
        private BindingManagerBase EnsureListManager(object dataSource, string? dataMember, bool coalesceSweep = false)
        {
            using var lookup = BindingCostProbe.Measure(BindingCostProbe.Phase.ContextLookup);
            BindingManagerBase? bindingManagerBase = null;

            dataMember ??= string.Empty;

            // Check whether data source wants to provide its own binding managers
            // (but fall through to old logic if it fails to provide us with one)
            if (dataSource is ICurrencyManagerProvider currencyManagerProvider)
            {
                bindingManagerBase = currencyManagerProvider.GetRelatedCurrencyManager(dataMember);
                if (bindingManagerBase is not null)
                {
                    return bindingManagerBase;
                }
            }

            // Check for previously created binding manager
            HashKey key;
            using (BindingCostProbe.Measure(BindingCostProbe.Phase.ManagerKeyAllocation))
                key = GetKey(dataSource, dataMember);
            if (_listManagers.TryGetValue(key, out WeakReference? wRef) && wRef is not null)
            {
                bindingManagerBase = (BindingManagerBase?)wRef.Target;
            }

            if (bindingManagerBase is not null)
            {
                return bindingManagerBase;
            }

            if (dataMember.Length == 0)
            {
                using var creation = BindingCostProbe.Measure(BindingCostProbe.Phase.ManagerCreation);
                // No data member specified, so create binding manager directly on the data source
                if (dataSource is IList or IListSource)
                {
                    // IListSource so we can bind the dataGrid to a table and a dataSet
                    bindingManagerBase = new CurrencyManager(dataSource);
                }
                else
                {
                    // Otherwise assume simple property binding
                    bindingManagerBase = new PropertyManager(dataSource);
                }
            }
            else
            {
                // Data member specified, so get data source's binding manager, and hook a 'related' binding manager to it
                int lastDot = dataMember.LastIndexOf('.');
                string dataPath = (lastDot == -1) ? string.Empty : dataMember[..lastDot];
                string dataField = dataMember[(lastDot + 1)..];

                BindingManagerBase formerManager = EnsureListManager(dataSource, dataPath);

                PropertyDescriptor? prop = formerManager.GetItemProperties().Find(dataField, true)
                    ?? throw new ArgumentException(string.Format(SR.RelatedListManagerChild, dataField));

                bindingManagerBase = typeof(IList).IsAssignableFrom(prop.PropertyType)
                    ? new RelatedCurrencyManager(formerManager, dataField)
                    : new RelatedPropertyManager(formerManager, dataField);
            }

            // if wRef is null, then it is the first time we want this bindingManagerBase: so add it
            // if wRef is not null, then the bindingManagerBase was GC'd at some point: keep the old wRef and change its target
            if (wRef is null)
            {
                WeakReference reference;
                using (BindingCostProbe.Measure(BindingCostProbe.Phase.ManagerWeakHandle))
                    reference = new WeakReference(bindingManagerBase, false);
                _listManagers.Add(key, reference);
            }
            else
            {
                wRef.Target = bindingManagerBase;
            }

            if ((coalesceSweep || CoalesceClassicWeakManagerSweeps && dataSource is not ICustomTypeDescriptor) && !_exposedWeakManagers)
            {
                // Weak targets can only disappear at a collection while the dictionary
                // owns the references. Read the epoch before scanning so a concurrent
                // collection during the scan will still trigger a subsequent sweep.
                var collections = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
                if (_lastCoalescedSweep != collections)
                {
                    ScrubWeakRefs();
                    _lastCoalescedSweep = collections;
                }
            }
            else
            {
                ScrubWeakRefs();
            }
            // Return the final binding manager
            return bindingManagerBase;
        }

        private static void CheckPropertyBindingCycles(BindingContext newBindingContext, Binding propBinding)
        {
            Debug.Assert(newBindingContext is not null, "Always called with a non-null BindingContext");
            Debug.Assert(propBinding is not null, "Always called with a non-null Binding.");

            if (propBinding.BindableComponent is not null && newBindingContext.Contains(propBinding.BindableComponent, string.Empty))
            {
                // this way we do not add a bindingManagerBase to the
                // bindingContext if there isn't one already
                BindingManagerBase bindingManagerBase = newBindingContext.EnsureListManager(propBinding.BindableComponent, string.Empty);
                for (int i = 0; i < bindingManagerBase.Bindings.Count; i++)
                {
                    Binding binding = bindingManagerBase.Bindings[i];
                    if (binding.DataSource == propBinding.BindableComponent)
                    {
                        if (propBinding.BindingMemberInfo.BindingMember.Equals(binding.PropertyName))
                        {
                            throw new ArgumentException(string.Format(SR.DataBindingCycle, binding.PropertyName), nameof(propBinding));
                        }
                    }
                    else if (propBinding.BindingManagerBase is PropertyManager)
                    {
                        CheckPropertyBindingCycles(newBindingContext, binding);
                    }
                }
            }
        }

        private void ScrubWeakRefs()
        {
            using var sweep = BindingCostProbe.Measure(BindingCostProbe.Phase.WeakManagerSweep);
            // Dictionary.Remove preserves active enumerators on the supported runtimes.
            // Reclaim expired entries directly without allocating a temporary key list.
            foreach (var (key, manager) in _listManagers)
            {
                if (manager.Target is null)
                    _listManagers.Remove(key);
            }
        }

        /// <summary>
        ///  Associates a Binding with a different BindingContext. Intended for use by components
        ///  that support IBindableComponent, to update their Bindings when the value of
        ///  IBindableComponent.BindingContext is changed.
        /// </summary>
        public static void UpdateBinding(BindingContext? newBindingContext, Binding binding)
        {
            ArgumentNullException.ThrowIfNull(binding);

            BindingManagerBase? oldManager = binding.BindingManagerBase;
            if (oldManager is not null) {
                using var removal = BindingCostProbe.Measure(BindingCostProbe.Phase.ManagerRemoval);
                oldManager.Bindings.Remove(binding);
            }

            if (newBindingContext is not null)
            {
                // we need to first check for cycles before adding this binding to the collection
                // of bindings.
                if (binding.BindingManagerBase is PropertyManager)
                {
                    CheckPropertyBindingCycles(newBindingContext, binding);
                }

                BindingManagerBase newManager = newBindingContext.EnsureListManager(binding.DataSource!,
                    binding.BindingMemberInfo.BindingPath, binding.CanCoalesceWeakManagerSweeps);
                using var registration = BindingCostProbe.Measure(BindingCostProbe.Phase.ManagerRegistration);
                newManager.Bindings.Add(binding);
            }
        }
    }
}
