using ModernFormsNext.Layout;
using ModernFormsNext.Extensions;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace ModernFormsNext.DataBinding
{
    /// <summary>
    ///  Represents a simple binding of a value in a list and the property of a control.
    /// </summary>
    [TypeConverter(typeof(ListBindingConverter))]
    public partial class Binding
    {
        // Feature switch, when set to false, binding is not supported in trimmed applications.
        [FeatureSwitchDefinition("ModernFormsNext.Binding.IsSupported")]
#pragma warning disable IDE0075 // Simplify conditional expression - the simpler expression is hard to read
        internal static bool IsSupported { get; } =
            AppContext.TryGetSwitch("ModernFormsNext.Binding.IsSupported", out bool isSupported)
                ? isSupported
                : true;
#pragma warning restore IDE0075

        private BindingManagerBase? _bindingManagerBase;

        private readonly BindToObject _bindToObject;
        private CompiledBindingSourceAccessor? _compiledSourceRead;
        private bool _coalesceWeakManagerSweeps;

        // This experiment only replaces direct one-way source reads. Source writes,
        // chaining, property-change notification and target updates use the existing binding.
        internal static Binding CreateWithCompiledSourceRead(string propertyName, object dataSource,
            CompiledBindingSourceAccessor accessor, bool coalesceWeakManagerSweeps = false)
        {
            ArgumentNullException.ThrowIfNull(dataSource);
            ArgumentNullException.ThrowIfNull(accessor);
            return new Binding(propertyName, dataSource, accessor.MemberName, formattingEnabled: true,
                DataSourceUpdateMode.Never)
            {
                _compiledSourceRead = accessor,
                _coalesceWeakManagerSweeps = coalesceWeakManagerSweeps
            };
        }

        internal bool CanCoalesceWeakManagerSweeps =>
            _coalesceWeakManagerSweeps &&
            DataSource is { } source && source is not ICustomTypeDescriptor &&
            source.GetType() == _compiledSourceRead?.SourceType &&
            BindingMemberInfo.BindingPath.Length == 0;

        private PropertyDescriptor? _propInfo;
        private PropertyDescriptor? _propIsNullInfo;
        private EventDescriptor? _validateInfo;
        private TypeConverter? _propInfoConverter;

        private BindingStates _state;

        // formatting stuff
        private string _formatString = string.Empty;
        private IFormatProvider? _formatInfo;
        private object? _nullValue;
        private object? _dsNullValue = BindingValueFormatter.GetDefaultDataSourceNullValue(null);
        private ConvertEventHandler? _onParse;
        private ConvertEventHandler? _onFormat;

        // binding stuff
        private ControlUpdateMode _controlUpdateMode = ControlUpdateMode.OnPropertyChanged;
        private BindingCompleteEventHandler? _onComplete;

        /// <summary>
        ///  Initializes a new instance of the <see cref="Binding"/> class
        ///  that binds a property on the owning control to a property on a data source.
        /// </summary>
        /// <param name="propertyName">The name of the bindable component property to update.</param>
        /// <param name="dataSource">The data source object, list, or <see cref="BindingSource"/>.</param>
        /// <param name="dataMember">The property or list member path on the data source.</param>
        public Binding(string propertyName, object? dataSource, string? dataMember)
            : this(
                  propertyName,
                  dataSource,
                  dataMember,
                  formattingEnabled: false,
                  0,
                  nullValue: null,
                  formatString: string.Empty,
                  formatInfo: null)
        {
        }

        /// <summary>
        ///  Initializes a new instance of the <see cref="Binding"/> class with optional
        ///  formatting support.
        /// </summary>
        /// <param name="propertyName">The name of the bindable component property to update.</param>
        /// <param name="dataSource">The data source object, list, or <see cref="BindingSource"/>.</param>
        /// <param name="dataMember">The property or list member path on the data source.</param>
        /// <param name="formattingEnabled">
        ///  <see langword="true"/> to enable format and parse conversion behavior; otherwise,
        ///  <see langword="false"/>.
        /// </param>
        public Binding(
            string propertyName,
            object? dataSource,
            string? dataMember,
            bool formattingEnabled)
            : this(
                  propertyName,
                  dataSource,
                  dataMember,
                  formattingEnabled,
                  0,
                  nullValue: null,
                  formatString: string.Empty,
                  formatInfo: null)
        {
        }

        /// <summary>
        ///  Initializes a new instance of the <see cref="Binding"/> class with optional
        ///  formatting support and a data source update mode.
        /// </summary>
        /// <param name="propertyName">The name of the bindable component property to update.</param>
        /// <param name="dataSource">The data source object, list, or <see cref="BindingSource"/>.</param>
        /// <param name="dataMember">The property or list member path on the data source.</param>
        /// <param name="formattingEnabled">
        ///  <see langword="true"/> to enable format and parse conversion behavior; otherwise,
        ///  <see langword="false"/>.
        /// </param>
        /// <param name="dataSourceUpdateMode">When component changes are written back to the data source.</param>
        public Binding(
            string propertyName,
            object? dataSource,
            string? dataMember,
            bool formattingEnabled,
            DataSourceUpdateMode dataSourceUpdateMode)
            : this(
                  propertyName,
                  dataSource,
                  dataMember,
                  formattingEnabled,
                  dataSourceUpdateMode,
                  nullValue: null,
                  formatString: string.Empty,
                  formatInfo: null)
        {
        }

        /// <summary>
        ///  Initializes a new instance of the <see cref="Binding"/> class with optional
        ///  formatting support, a data source update mode, and a display value for null data.
        /// </summary>
        /// <param name="propertyName">The name of the bindable component property to update.</param>
        /// <param name="dataSource">The data source object, list, or <see cref="BindingSource"/>.</param>
        /// <param name="dataMember">The property or list member path on the data source.</param>
        /// <param name="formattingEnabled">
        ///  <see langword="true"/> to enable format and parse conversion behavior; otherwise,
        ///  <see langword="false"/>.
        /// </param>
        /// <param name="dataSourceUpdateMode">When component changes are written back to the data source.</param>
        /// <param name="nullValue">The value displayed by the component when the data source value is null.</param>
        public Binding(
            string propertyName,
            object? dataSource,
            string? dataMember,
            bool formattingEnabled,
            DataSourceUpdateMode dataSourceUpdateMode,
            object? nullValue)
            : this(
                  propertyName,
                  dataSource,
                  dataMember,
                  formattingEnabled,
                  dataSourceUpdateMode,
                  nullValue,
                  formatString: string.Empty,
                  formatInfo: null)
        {
        }

        /// <summary>
        ///  Initializes a new instance of the <see cref="Binding"/> class with optional
        ///  formatting support, a data source update mode, a null display value, and a format string.
        /// </summary>
        /// <param name="propertyName">The name of the bindable component property to update.</param>
        /// <param name="dataSource">The data source object, list, or <see cref="BindingSource"/>.</param>
        /// <param name="dataMember">The property or list member path on the data source.</param>
        /// <param name="formattingEnabled">
        ///  <see langword="true"/> to enable format and parse conversion behavior; otherwise,
        ///  <see langword="false"/>.
        /// </param>
        /// <param name="dataSourceUpdateMode">When component changes are written back to the data source.</param>
        /// <param name="nullValue">The value displayed by the component when the data source value is null.</param>
        /// <param name="formatString">The format string used when the data source value supports formatting.</param>
        public Binding(
            string propertyName,
            object? dataSource,
            string? dataMember,
            bool formattingEnabled,
            DataSourceUpdateMode dataSourceUpdateMode,
            object? nullValue,
            string formatString)
            : this(
                  propertyName,
                  dataSource,
                  dataMember,
                  formattingEnabled,
                  dataSourceUpdateMode,
                  nullValue,
                  formatString,
                  formatInfo: null)
        {
        }

        /// <summary>
        ///  Initializes a new instance of the <see cref="Binding"/> class with the full
        ///  formatting and update configuration.
        /// </summary>
        /// <param name="propertyName">The name of the bindable component property to update.</param>
        /// <param name="dataSource">The data source object, list, or <see cref="BindingSource"/>.</param>
        /// <param name="dataMember">The property or list member path on the data source.</param>
        /// <param name="formattingEnabled">
        ///  <see langword="true"/> to enable format and parse conversion behavior; otherwise,
        ///  <see langword="false"/>.
        /// </param>
        /// <param name="dataSourceUpdateMode">When component changes are written back to the data source.</param>
        /// <param name="nullValue">The value displayed by the component when the data source value is null.</param>
        /// <param name="formatString">The format string used when the data source value supports formatting.</param>
        /// <param name="formatInfo">The culture or format provider used during conversion.</param>
        public Binding(
            string propertyName,
            object? dataSource,
            string? dataMember,
            bool formattingEnabled,
            DataSourceUpdateMode dataSourceUpdateMode,
            object? nullValue,
            string formatString,
            IFormatProvider? formatInfo)
        {
            DataSource = dataSource;
            BindingMemberInfo = new BindingMemberInfo(dataMember);
            _bindToObject = new BindToObject(this);

            PropertyName = propertyName;
            _state.ChangeFlags(BindingStates.FormattingEnabled, formattingEnabled);
            _formatString = formatString;
            _nullValue = nullValue;
            _formatInfo = formatInfo;
            DataSourceUpdateMode = dataSourceUpdateMode;

            CheckBinding();
        }

        /// <summary>
        ///  Gets the object, list, or binding source that supplies the data for this binding.
        /// </summary>
        public object? DataSource { get; }

        /// <summary>
        ///  Gets the parsed data member path used to locate the bound value.
        /// </summary>
        public BindingMemberInfo BindingMemberInfo { get; }

        /// <summary>
        ///  Gets the control to which the binding belongs.
        /// </summary>
        [DefaultValue(null)]
        public IBindableComponent? BindableComponent { get; private set; }

        /// <summary>
        ///  Gets the control to which the binding belongs.
        /// </summary>
        [DefaultValue(null)]
        public Control? Control => BindableComponent as Control;

        /// <summary>
        ///  Is the bindable component in a 'created' (ready-to-use) state? For controls,
        ///  this depends on whether the window handle has been created yet. For everything
        ///  else, we'll assume they are always in a created state.
        /// </summary>
        internal static bool IsComponentCreated(IBindableComponent? component)
        {
            return component is not Control control || control.Created;
        }

        /// <summary>
        ///  Instance-specific property equivalent to the static method above
        /// </summary>
        internal bool ComponentCreated => IsComponentCreated(BindableComponent);

        private void FormLoaded(object? sender, EventArgs e)
        {
            Debug.Assert(sender == BindableComponent, "which other control can send us the Load event?");
            // update the binding
            CheckBinding();
        }

        internal void SetBindableComponent(IBindableComponent? value)
        {
            if (BindableComponent != value)
            {
                IBindableComponent? oldTarget = BindableComponent;
                BindTarget(false);
                BindableComponent = value;
                BindTarget(true);
                try
                {
                    CheckBinding();
                }
                catch
                {
                    BindTarget(false);
                    BindableComponent = oldTarget;
                    BindTarget(true);
                    throw;
                }

                // We are essentially doing to the listManager what we were doing to the
                // BindToObject: bind only when the control is created and it has a BindingContext
                BindingContext.UpdateBinding((BindableComponent is not null && IsComponentCreated(BindableComponent) ? BindableComponent.BindingContext : null), this);
                if (value is Form form)
                {
                    form.Shown += FormLoaded;
                }
            }
        }

        /// <summary>
        ///  Gets a value indicating whether the binding is active.
        /// </summary>
        public bool IsBinding { get; private set; }

        /// <summary>
        ///  Gets the <see cref="BindingManagerBase"/> of this binding that
        ///  allows enumeration of a set of bindings.
        /// </summary>
        public BindingManagerBase? BindingManagerBase
        {
            get => _bindingManagerBase;
            internal set
            {
                if (_bindingManagerBase != value)
                {
                    if (_bindingManagerBase is CurrencyManager oldCurrencyManager)
                    {
                        oldCurrencyManager.MetaDataChanged -= binding_MetaDataChanged;
                    }

                    _bindingManagerBase = value;

                    if (value is CurrencyManager newCurrencyManager)
                    {
                        newCurrencyManager.MetaDataChanged += binding_MetaDataChanged;
                    }

                    _bindToObject.SetBindingManagerBase(value);
                    CheckBinding();
                }
            }
        }

        /// <summary>
        ///  Gets or sets the property on the control to bind to.
        /// </summary>
        [DefaultValue("")]
        public string PropertyName { get; } = string.Empty;

        /// <summary>
        ///  Occurs when a data push or pull operation for this binding completes.
        /// </summary>
        /// <remarks>
        ///  Handlers may inspect <see cref="BindingCompleteEventArgs.BindingCompleteState"/> and
        ///  set <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to cancel the current
        ///  binding operation.
        /// </remarks>
        public event BindingCompleteEventHandler? BindingComplete
        {
            add => _onComplete += value;
            remove => _onComplete -= value;
        }

        /// <summary>
        ///  Occurs when a formatted component value is being parsed before it is written to
        ///  the data source.
        /// </summary>
        public event ConvertEventHandler? Parse
        {
            add => _onParse += value;
            remove => _onParse -= value;
        }

        /// <summary>
        ///  Occurs when a data source value is being formatted before it is assigned to
        ///  the bound component property.
        /// </summary>
        public event ConvertEventHandler? Format
        {
            add => _onFormat += value;
            remove => _onFormat -= value;
        }

        /// <summary>
        ///  Gets or sets a value indicating whether format and parse conversion behavior is enabled.
        /// </summary>
        /// <remarks>
        ///  Changing this value on an active binding refreshes the component from the data source.
        /// </remarks>
        [DefaultValue(false)]
        public bool FormattingEnabled
        {
            // A note about FormattingEnabled: This flag was introduced in Whidbey, to enable new
            // formatting features. However, it is also used to trigger other new Whidbey binding
            // behavior not related to formatting (such as error handling). This preserves Everett
            // legacy behavior for old bindings (where FormattingEnabled = false).
            get => _state.HasFlag(BindingStates.FormattingEnabled);
            set
            {
                if (_state.HasFlag(BindingStates.FormattingEnabled) != value)
                {
                    _state.ChangeFlags(BindingStates.FormattingEnabled, value);
                    if (IsBinding)
                    {
                        PushData();
                    }
                }
            }
        }

        /// <summary>
        ///  Gets or sets the format provider used when converting values for this binding.
        /// </summary>
        /// <remarks>
        ///  Changing this value on an active binding refreshes the component from the data source.
        /// </remarks>
        [DefaultValue(null)]
        public IFormatProvider? FormatInfo
        {
            get => _formatInfo;
            set
            {
                if (_formatInfo != value)
                {
                    _formatInfo = value;
                    if (IsBinding)
                    {
                        PushData();
                    }
                }
            }
        }

        /// <summary>
        ///  Gets or sets the format string used when formatting data source values for display.
        /// </summary>
        /// <remarks>
        ///  Changing this value on an active binding refreshes the component from the data source.
        /// </remarks>
        public string FormatString
        {
            get => _formatString;
            set
            {
                value ??= string.Empty;

                if (!value.Equals(_formatString))
                {
                    _formatString = value;
                    if (IsBinding)
                    {
                        PushData();
                    }
                }
            }
        }

        /// <summary>
        ///  Gets or sets the value displayed by the component when the data source value is null.
        /// </summary>
        /// <remarks>
        ///  Changing this value on an active binding refreshes the component when the current data
        ///  source value represents null.
        /// </remarks>
        public object? NullValue
        {
            get => _nullValue;
            set
            {
                // Try to compare logical values, not object references...
                if (!Equals(_nullValue, value))
                {
                    _nullValue = value;

                    // If data member is currently DBNull, force update of bound
                    // control property so that it displays the new NullValue
                    if (IsBinding && BindingValueFormatter.IsNullData(_bindToObject.GetValue(), _dsNullValue))
                    {
                        PushData();
                    }
                }
            }
        }

        /// <summary>
        ///  Gets or sets the value written to the data source when the component value represents null.
        /// </summary>
        /// <remarks>
        ///  The default is <see langword="null"/> for nullable value types and <see cref="DBNull.Value"/>
        ///  for non-nullable types.
        /// </remarks>
        public object? DataSourceNullValue
        {
            get => _dsNullValue;
            set
            {
                // Try to compare logical values, not object references...
                if (!Equals(_dsNullValue, value))
                {
                    // Save old Value
                    object? oldValue = _dsNullValue;

                    // Set value
                    _dsNullValue = value;

                    _state.ChangeFlags(BindingStates.DataSourceNullValueSet, true);

                    // If control's property is capable of displaying a special value for DBNull,
                    // and the DBNull status of data source's property has changed, force the
                    // control property to refresh itself from the data source property.
                    if (IsBinding)
                    {
                        object? dsValue = _bindToObject.GetValue();

                        // Check previous DataSourceNullValue for null
                        if (BindingValueFormatter.IsNullData(dsValue, oldValue))
                        {
                            // Update DataSource Value to new DataSourceNullValue
                            WriteValue();
                        }

                        // Check current DataSourceNullValue
                        if (BindingValueFormatter.IsNullData(dsValue, value))
                        {
                            // Update Control because the DataSource is now null
                            ReadValue();
                        }
                    }
                }
            }
        }

        /// <summary>
        ///  Gets or sets when the bound component property is refreshed from the data source.
        /// </summary>
        /// <remarks>
        ///  Changing this value on an active binding refreshes the component from the data source.
        /// </remarks>
        [DefaultValue(ControlUpdateMode.OnPropertyChanged)]
        public ControlUpdateMode ControlUpdateMode
        {
            get => _controlUpdateMode;
            set
            {
                if (_controlUpdateMode != value)
                {
                    _controlUpdateMode = value;

                    // Refresh the control from the data source, to reflect the new update mode
                    if (IsBinding)
                    {
                        PushData();
                    }
                }
            }
        }

        /// <summary>
        ///  Gets or sets when changes to the bound component property are written back to the data source.
        /// </summary>
        [DefaultValue(DataSourceUpdateMode.OnValidation)]
        public DataSourceUpdateMode DataSourceUpdateMode { get; set; } = DataSourceUpdateMode.OnValidation;

        private void BindTarget(bool bind)
        {
            if (BindableComponent is null)
            {
                return;
            }

            if (bind)
            {
                using var subscription = BindingCostProbe.Measure(BindingCostProbe.Phase.TargetSubscription);
                if (IsBinding)
                {
                    if (_propInfo is not null)
                    {
                        EventHandler handler = new(Target_PropertyChanged);
                        _propInfo.AddValueChanged(BindableComponent, handler);
                    }

                    if (_validateInfo is not null)
                    {
                        CancelEventHandler handler = new(Target_Validate);
                        _validateInfo.AddEventHandler(BindableComponent, handler);
                    }
                }
            }
            else
            {
                using var unsubscription = BindingCostProbe.Measure(BindingCostProbe.Phase.TargetUnsubscription);
                if (_propInfo is not null)
                {
                    EventHandler handler = new(Target_PropertyChanged);
                    _propInfo.RemoveValueChanged(BindableComponent, handler);
                }

                if (_validateInfo is not null)
                {
                    CancelEventHandler handler = new(Target_Validate);
                    _validateInfo.RemoveEventHandler(BindableComponent, handler);
                }
            }
        }

        private void binding_MetaDataChanged(object? sender, EventArgs e)
        {
            Debug.Assert(sender == _bindingManagerBase, "we should only receive notification from our binding manager base");
            CheckBinding();
        }

        private void CheckBinding()
        {
            _bindToObject.CheckBinding();

            if (BindableComponent is not null && !string.IsNullOrEmpty(PropertyName))
            {
                using var discovery = BindingCostProbe.Measure(BindingCostProbe.Phase.TargetDescriptor);
                BindableComponent.DataBindings.CheckDuplicates(this);

                Type controlClass = BindableComponent.GetType();

                // Check Properties
                string propertyNameIsNull = PropertyName + "IsNull";
                PropertyDescriptor? tempPropInfo = null;
                PropertyDescriptor? tempPropIsNullInfo = null;
                PropertyDescriptorCollection propInfos;

                // If the control is being inherited, then get the properties for
                // the control's type rather than for the control itself. Getting
                // properties for the control will merge the control's properties with
                // those of its designer. Normally we want that, but for
                // inherited controls we don't because an inherited control should
                // "act" like a runtime control.
                InheritanceAttribute? attr = (InheritanceAttribute?)TypeDescriptor.GetAttributes(BindableComponent)[typeof(InheritanceAttribute)];
                if (attr is not null && attr.InheritanceLevel != InheritanceLevel.NotInherited)
                {
                    propInfos = TypeDescriptor.GetProperties(controlClass);
                }
                else
                {
                    propInfos = TypeDescriptor.GetProperties(BindableComponent);
                }

                for (int i = 0; i < propInfos.Count; i++)
                {
                    if (tempPropInfo is null && string.Equals(propInfos[i].Name, PropertyName, StringComparison.OrdinalIgnoreCase))
                    {
                        tempPropInfo = propInfos[i];
                        if (tempPropIsNullInfo is not null)
                        {
                            break;
                        }
                    }

                    if (tempPropIsNullInfo is null && string.Equals(propInfos[i].Name, propertyNameIsNull, StringComparison.OrdinalIgnoreCase))
                    {
                        tempPropIsNullInfo = propInfos[i];
                        if (tempPropInfo is not null)
                        {
                            break;
                        }
                    }
                }

                if (tempPropInfo is null)
                {
                    throw new ArgumentException(string.Format(SR.ListBindingBindProperty, PropertyName), nameof(PropertyName));
                }

                if (tempPropInfo.IsReadOnly && _controlUpdateMode != ControlUpdateMode.Never)
                {
                    throw new ArgumentException(string.Format(SR.ListBindingBindPropertyReadOnly, PropertyName), nameof(PropertyName));
                }

                _propInfo = tempPropInfo;
                _propInfoConverter = _propInfo.Converter;

                if (tempPropIsNullInfo is not null && tempPropIsNullInfo.PropertyType == typeof(bool) && !tempPropIsNullInfo.IsReadOnly)
                {
                    _propIsNullInfo = tempPropIsNullInfo;
                }

                // Check events
                EventDescriptor? tempValidateInfo = null;
                string validateName = "Validating";
                EventDescriptorCollection eventInfos = TypeDescriptor.GetEvents(BindableComponent);
                for (int i = 0; i < eventInfos.Count; i++)
                {
                    if (tempValidateInfo is null && string.Equals(eventInfos[i]!.Name, validateName, StringComparison.OrdinalIgnoreCase))
                    {
                        tempValidateInfo = eventInfos[i];
                        break;
                    }
                }

                // Control validation runs this binding after ALL public Validating observers.
                // Keep event discovery for other components that own their validation lifecycle.
                _validateInfo = BindableComponent is Control ? null : tempValidateInfo;
            }
            else
            {
                _propInfo = null;
                _validateInfo = null;
            }

            // go see if we become bound now.
            UpdateIsBinding();
        }

        internal bool ControlAtDesignTime()
        {
            if (BindableComponent is not IComponent comp)
            {
                return false;
            }

            return comp.Site?.DesignMode ?? false;
        }

        private object? GetDataSourceNullValue(Type? type) =>
            _state.HasFlag(BindingStates.DataSourceNullValueSet) ? _dsNullValue : BindingValueFormatter.GetDefaultDataSourceNullValue(type);

        private object? GetPropValue()
        {
            if (_propIsNullInfo is not null && (bool?)_propIsNullInfo.GetValue(BindableComponent) == true)
            {
                return DataSourceNullValue;
            }

            return _propInfo?.GetValue(BindableComponent) ?? DataSourceNullValue;
        }

        private BindingCompleteEventArgs CreateBindingCompleteEventArgs(BindingCompleteContext context, Exception? ex)
        {
            bool cancel = false;
            string errorText;
            BindingCompleteState state = BindingCompleteState.Success;

            if (ex is not null)
            {
                // If an exception was provided, report that
                errorText = ex.Message;
                state = BindingCompleteState.Exception;
                cancel = true;
            }
            else
            {
                // If data error info on data source for this binding, report that
                errorText = _bindToObject.DataErrorText;

                // We should not cancel with an IDataErrorInfo error - we didn't in Everett
                if (!string.IsNullOrEmpty(errorText))
                {
                    state = BindingCompleteState.DataError;
                }
            }

            return new BindingCompleteEventArgs(this, state, context, errorText, ex, cancel);
        }

        /// <summary>
        ///  Raises the <see cref="BindingComplete"/> event.
        /// </summary>
        /// <param name="e">The event data for the completed binding operation.</param>
        protected virtual void OnBindingComplete(BindingCompleteEventArgs e)
        {
            if (!_state.HasFlag(BindingStates.InOnBindingComplete))
            {
                try
                {
                    _state.ChangeFlags(BindingStates.InOnBindingComplete, true);
                    _onComplete?.Invoke(this, e);
                }
                catch (Exception ex) when (!WindowsFormsUtils.IsCriticalException(ex))
                {
                    // BindingComplete event is intended primarily as an "FYI" event with support for cancellation.
                    // User code should not be throwing exceptions from this event as a way to signal new error conditions (they should use
                    // things like the Format or Parse events for that). Exceptions thrown here can mess up currency manager behavior big time.
                    // For now, eat any non-critical exceptions and instead just cancel the current push/pull operation.
                    e?.Cancel = true;
                }
                finally
                {
                    _state.ChangeFlags(BindingStates.InOnBindingComplete, false);
                }
            }
        }

        /// <summary>
        ///  Raises the <see cref="Parse"/> event.
        /// </summary>
        /// <param name="cevent">The conversion event data.</param>
        protected virtual void OnParse(ConvertEventArgs cevent)
        {
            _onParse?.Invoke(this, cevent);

            if (!_state.HasFlag(BindingStates.FormattingEnabled) && cevent is not null)
            {
                if (!(cevent.Value is DBNull) && cevent.Value is not null && cevent.DesiredType is not null && !cevent.DesiredType.IsInstanceOfType(cevent.Value) && (cevent.Value is IConvertible))
                {
                    cevent.Value = Convert.ChangeType(cevent.Value, cevent.DesiredType, CultureInfo.CurrentCulture);
                }
            }
        }

        /// <summary>
        ///  Raises the <see cref="Format"/> event.
        /// </summary>
        /// <param name="cevent">The conversion event data.</param>
        protected virtual void OnFormat(ConvertEventArgs cevent)
        {
            _onFormat?.Invoke(this, cevent);

            if (!_state.HasFlag(BindingStates.FormattingEnabled) && cevent is not null)
            {
                if (!(cevent.Value is DBNull) && cevent.DesiredType is not null && !cevent.DesiredType.IsInstanceOfType(cevent.Value) && (cevent.Value is IConvertible))
                {
                    cevent.Value = Convert.ChangeType(cevent.Value, cevent.DesiredType, CultureInfo.CurrentCulture);
                }
            }
        }

        private object? ParseObject(object? value)
        {
            Type? type = _bindToObject.BindToType;
            Debug.Assert(type is not null);
            if (_state.HasFlag(BindingStates.FormattingEnabled))
            {
                // Fire the Parse event so that user code gets a chance to supply the parsed value for us
                ConvertEventArgs e = new(value, type);
                OnParse(e);

                object? newValue = e.Value;
                if (!Equals(value, newValue))
                {
                    // If event handler replaced formatted value with parsed value, use that
                    return newValue;
                }
                else
                {
                    // Otherwise parse the formatted value ourselves
                    TypeConverter? fieldInfoConverter = null;
                    if (_bindToObject.FieldInfo is not null)
                    {
                        fieldInfoConverter = _bindToObject.FieldInfo.Converter;
                    }

                    return BindingValueFormatter.ParseObject(
                        value,
                        type,
                        (value is null ? _propInfo!.PropertyType : value.GetType()),
                        fieldInfoConverter,
                        _propInfoConverter,
                        _formatInfo,
                        _nullValue,
                        GetDataSourceNullValue(type));
                }
            }
            else
            {
                ConvertEventArgs e = new(value, type);

                // First try: use the OnParse event
                OnParse(e);
                if (e.Value is not null && (e.Value.GetType().IsSubclassOf(type) || e.Value.GetType() == type || e.Value is DBNull))
                {
                    return e.Value;
                }

                // Second try: use the TypeConverter
                TypeConverter typeConverter = TypeDescriptor.GetConverter(value is not null ? value.GetType() : typeof(object));
                if (typeConverter is not null && typeConverter.CanConvertTo(type))
                {
                    return typeConverter.ConvertTo(value, type);
                }

                // Last try: use Convert.ToType
                if (value is IConvertible)
                {
                    object ret = Convert.ChangeType(value, type, CultureInfo.CurrentCulture);
                    if (ret is not null && (ret.GetType().IsSubclassOf(type) || ret.GetType() == type))
                    {
                        return ret;
                    }
                }

                return null;
            }
        }

        private object? FormatObject(object? value)
        {
            using var conversion = BindingCostProbe.Measure(BindingCostProbe.Phase.Conversion);
            // We will not format the object when the control is in design time.
            // This is because if we bind a boolean property on a control to a
            // row that is full of DBNulls then we cause problems in the shell.
            if (ControlAtDesignTime())
            {
                return value;
            }

            Type type = _propInfo!.PropertyType;
            if (_state.HasFlag(BindingStates.FormattingEnabled))
            {
                // Fire the Format event so that user code gets a chance to supply the formatted value for us
                ConvertEventArgs e = new(value, type);
                OnFormat(e);

                if (e.Value != value)
                {
                    // If event handler replaced parsed value with formatted value, use that
                    return e.Value;
                }
                else
                {
                    // Otherwise format the parsed value ourselves
                    TypeConverter? fieldInfoConverter = null;
                    if (_bindToObject.FieldInfo is not null)
                    {
                        fieldInfoConverter = _bindToObject.FieldInfo.Converter;
                    }

                    return BindingValueFormatter.FormatObject(value, type, fieldInfoConverter, _propInfoConverter, _formatString, _formatInfo, _nullValue, _dsNullValue);
                }
            }
            else
            {
                // first try: use the Format event
                ConvertEventArgs e = new(value, type);
                OnFormat(e);
                object? ret = e.Value;

                // Fire the Format event even if the control property is of type Object.
                if (type == typeof(object))
                {
                    return value;
                }

                // stop now if we have a value of a compatible type
                if (ret is not null && (ret.GetType().IsSubclassOf(type) || ret.GetType() == type))
                {
                    return ret;
                }

                // second try: use type converter for the desiredType
                TypeConverter typeConverter = TypeDescriptor.GetConverter(value is not null ? value.GetType() : typeof(object));
                if (typeConverter is not null && typeConverter.CanConvertTo(type))
                {
                    return typeConverter.ConvertTo(value, type);
                }

                // last try: use Convert.ChangeType
                if (value is IConvertible)
                {
                    ret = Convert.ChangeType(value, type, CultureInfo.CurrentCulture);
                    if (ret is not null && (ret.GetType().IsSubclassOf(type) || ret.GetType() == type))
                    {
                        return ret;
                    }
                }

                throw new FormatException(SR.ListBindingFormatFailed);
            }
        }

        /// <summary>
        ///  Pulls data from control property into data source. Returns bool indicating whether caller
        ///  should cancel the higher level operation. Raises a BindingComplete event regardless of
        ///  success or failure.
        ///
        ///  Control's validation engine calls this after public observers accept validation.
        ///  Other components still use Target_Validate. Binding managers and explicit WriteValue
        ///  also use this pipeline.
        /// </summary>
        internal bool PullData() => PullData(reformat: true, force: false);

        internal bool PullData(bool reformat) => PullData(reformat, force: false);

        // A validation write may invoke arbitrary parsers, formatters and model setters. Check
        // the request and binding identity between them, before allowing more side effects.
        private int controlValidationPendingDepth;
        internal void BeginControlValidation() => controlValidationPendingDepth++;
        internal void EndControlValidation() => controlValidationPendingDepth--;
        private bool IsControlValidationPending => controlValidationPendingDepth != 0 &&
            DataSourceUpdateMode == DataSourceUpdateMode.OnValidation;

        internal bool ValidateTarget(Control target, Func<bool> requestCurrent)
        {
            if (!IsBinding) return true;
            if (_state.HasFlag(BindingStates.InPushOrPull)) return false;
            var manager = BindingManagerBase;
            var item = manager?.Current;
            var field = _bindToObject.FieldInfo;
            var currency = manager as CurrencyManager;
            int position = currency?.Position ?? -1;
            var list = currency?.List;
            bool SameItem(object? actual) => ReferenceEquals(actual, item) ||
                (item is ValueType && Equals(actual, item));
            bool Current() => requestCurrent() && ReferenceEquals(BindableComponent, target) &&
                DataSourceUpdateMode == DataSourceUpdateMode.OnValidation && IsBinding &&
                ReferenceEquals(BindingManagerBase, manager) && ReferenceEquals(_bindToObject.FieldInfo, field) &&
                (currency is null || (currency.Position == position && ReferenceEquals(currency.List, list))) &&
                SameItem(manager?.Current);
            // A fieldless list binding replaces the current item itself. Expect that exact
            // replacement, while still rejecting currency/list changes from setter callbacks.
            void Writing(object? value) { if (field is null && currency is not null) item = value; }
            return Current() && !PullData(reformat: true, force: false, Current, Writing) && Current();
        }

        internal bool PullData(bool reformat, bool force, Func<bool>? validationCurrent = null,
            Action<object?>? validationWriting = null)
        {
            if (!force && validationCurrent is null && IsControlValidationPending) return false;
            // Don't update the control if the control update mode is never.
            if (ControlUpdateMode == ControlUpdateMode.Never)
            {
                reformat = false;
            }

            bool parseFailed = false;
            object? parsedValue = null;
            Exception? lastException = null;

            // Check whether binding has been suspended or is simply not possible right now
            if (!IsBinding)
            {
                return false;
            }

            // If caller is not FORCING us to pull, determine whether we want to pull right now...
            if (!force)
            {
                // If control property supports change events, only pull if the value has been changed since
                // the last update (ie. its dirty). For properties that do NOT support change events, we cannot
                // track the dirty state, so we just have to pull all the time.
                if (_propInfo!.SupportsChangeEvents && !_state.HasFlag(BindingStates.Modified))
                {
                    return false;
                }

                // Don't pull if the update mode is 'Never' (ie. read-only binding)
                if (DataSourceUpdateMode == DataSourceUpdateMode.Never)
                {
                    return false;
                }
            }

            // Re-entrancy check between push and pull (new for Whidbey - requires FormattingEnabled)
            if (_state.HasFlag(BindingStates.InPushOrPull) && _state.HasFlag(BindingStates.FormattingEnabled))
            {
                return false;
            }

            _state.ChangeFlags(BindingStates.InPushOrPull, true);

            bool propertyRead = false;
            try
            {
                // Include the getter in the cleanup boundary: a throwing getter must not leave
                // this binding permanently marked as in-flight.
                object? value = GetPropValue();
                propertyRead = true;
                if (validationCurrent is not null && !validationCurrent()) return true;
                try { parsedValue = ParseObject(value); }
                catch (Exception ex) { lastException = ex; }
                if (validationCurrent is not null && !validationCurrent()) return true;

                // If parse failed, reset control property value back to original data source value.
                // An exception always indicates a parsing failure.
                if (lastException is not null || (!FormattingEnabled && parsedValue is null))
                {
                    parseFailed = true;
                    parsedValue = _bindToObject.GetValue();
                    if (validationCurrent is not null && !validationCurrent()) return true;
                }

                // Format the parsed value to be re-displayed in the control
                if (reformat)
                {
                    if (FormattingEnabled && parseFailed)
                    {
                        // If parsing fails, do NOT push the original data source value back
                        // into the control.
                    }
                    else
                    {
                        object? formattedObject = FormatObject(parsedValue);
                        if (validationCurrent is not null && !validationCurrent()) return true;
                        if (force || !FormattingEnabled || !Equals(formattedObject, value))
                        {
                            SetPropValue(formattedObject);
                            if (validationCurrent is not null && !validationCurrent()) return true;
                        }
                    }
                }

                // Put the value into the data model
                if (!parseFailed)
                {
                    validationWriting?.Invoke(parsedValue);
                    _bindToObject.SetValue(parsedValue, validationCurrent);
                }
            }
            catch (Exception ex) when (FormattingEnabled && propertyRead)
            {
                // Throw the exception unless this binding has formatting enabled
                lastException = ex;
            }
            finally
            {
                _state.ChangeFlags(BindingStates.InPushOrPull, false);
            }

            if (validationCurrent is not null && !validationCurrent()) return true;

            if (FormattingEnabled)
            {
                // Raise the BindingComplete event, giving listeners a chance to process any
                // errors that occurred and decide whether the operation should be cancelled.
                BindingCompleteEventArgs args = CreateBindingCompleteEventArgs(BindingCompleteContext.DataSourceUpdate, lastException);
                OnBindingComplete(args);
                if (validationCurrent is not null && (!validationCurrent() || parseFailed ||
                    args.BindingCompleteState != BindingCompleteState.Success)) return true;

                // If the operation completed successfully (and was not cancelled), we can clear the dirty flag
                // on this binding because we know the value in the control was valid and has been accepted by
                // the data source. But if the operation failed (or was cancelled), we must leave the dirty flag
                // alone, so that the control's value will continue to be re-validated and re-pulled later.
                if (args.BindingCompleteState == BindingCompleteState.Success && !args.Cancel)
                {
                    _state.ChangeFlags(BindingStates.Modified, false);
                }

                return args.Cancel;
            }
            else
            {
                // Legacy explicit/generic pulls retain their existing behavior. Native
                // validation must reject a failed parse even without BindingComplete events.
                if (validationCurrent is not null && (parseFailed || !string.IsNullOrEmpty(_bindToObject.DataErrorText))) return true;
                // Do not emit BindingComplete events, or allow the operation to be cancelled.
                // If we get this far, treat the operation as successful and clear the dirty flag.
                _state.ChangeFlags(BindingStates.Modified, false);
                return false;
            }
        }

        /// <summary>
        ///  Pushes data from data source into control property. Returns bool indicating whether caller
        ///  should cancel the higher level operation. Raises a BindingComplete event regardless of
        ///  success or failure.
        /// </summary>
        internal bool PushData() => PushData(force: false);

        internal bool PushData(bool force)
        {
            // Source notifications can synchronously refresh every binding on this control
            // during another participant's setter. Preserve values awaiting validation.
            if (!force && IsControlValidationPending) return false;
            object? dataSourceValue;
            Exception? lastException = null;

            // Don't push if update mode is 'Never' (unless caller is FORCING us to push)
            if (!force && ControlUpdateMode == ControlUpdateMode.Never)
            {
                return false;
            }

            // Re-entrancy check between push and pull
            if (_state.HasFlag(BindingStates.InPushOrPull) && _state.HasFlag(BindingStates.FormattingEnabled))
            {
                return false;
            }

            _state.ChangeFlags(BindingStates.InPushOrPull, true);

            try
            {
                if (IsBinding)
                {
                    dataSourceValue = _bindToObject.GetValue();
                    object? controlValue = FormatObject(dataSourceValue);
                    SetPropValue(controlValue);
                    _state.ChangeFlags(BindingStates.Modified, false);
                }
                else
                {
                    SetPropValue(null);
                }
            }
            catch (Exception ex) when (FormattingEnabled)
            {
                // Re-throw the exception unless this binding has formatting enabled
                lastException = ex;
            }
            finally
            {
                _state.ChangeFlags(BindingStates.InPushOrPull, false);
            }

            if (FormattingEnabled)
            {
                // Raise the BindingComplete event, giving listeners a chance to process any errors that occurred, and decide
                // whether the operation should be cancelled. But don't emit the event if we didn't actually update the control.
                BindingCompleteEventArgs args = CreateBindingCompleteEventArgs(BindingCompleteContext.ControlUpdate, lastException);
                OnBindingComplete(args);

                return args.Cancel;
            }
            else
            {
                // Do not emit BindingComplete events, or allow the operation to be cancelled.
                return false;
            }
        }

        /// <summary>
        ///  Reads current value from data source, and sends this to the control.
        /// </summary>
        public void ReadValue() => PushData(force: true);

        /// <summary>
        ///  Takes current value from control, and writes this out to the data source.
        /// </summary>
        public void WriteValue() => PullData(reformat: true, force: true);

        private void SetPropValue(object? value)
        {
            using var write = BindingCostProbe.Measure(BindingCostProbe.Phase.TargetWrite);
            // we will not pull the data from the back end into the control
            // when the control is in design time. this is because if we bind a boolean property on a control
            // to a row that is full of DBNulls then we cause problems in the shell.
            if (ControlAtDesignTime())
            {
                return;
            }

            _state.ChangeFlags(BindingStates.InSetPropValue, true);

            try
            {
                bool isNull = value is null || BindingValueFormatter.IsNullData(value, DataSourceNullValue);
                using var descriptorWrite = BindingCostProbe.Measure(BindingCostProbe.Phase.TargetDescriptorWrite);
                if (isNull)
                {
                    if (_propIsNullInfo is not null)
                    {
                        _propIsNullInfo.SetValue(BindableComponent, true);
                    }
                    else if (_propInfo is not null)
                    {
                        if (_propInfo.PropertyType == typeof(object))
                        {
                            _propInfo.SetValue(BindableComponent, DataSourceNullValue);
                        }
                        else
                        {
                            _propInfo.SetValue(BindableComponent, null);
                        }
                    }
                }
                else
                {
                    _propInfo!.SetValue(BindableComponent, value);
                }
            }
            finally
            {
                _state.ChangeFlags(BindingStates.InSetPropValue, false);
            }
        }

        private bool ShouldSerializeFormatString() => !string.IsNullOrEmpty(_formatString);

        private bool ShouldSerializeNullValue() => _nullValue is not null;

        private bool ShouldSerializeDataSourceNullValue() =>
           _state.HasFlag(BindingStates.DataSourceNullValueSet) && _dsNullValue != BindingValueFormatter.GetDefaultDataSourceNullValue(null);

        private void Target_PropertyChanged(object? sender, EventArgs e)
        {
            if (_state.HasFlag(BindingStates.InSetPropValue))
            {
                return;
            }

            if (IsBinding)
            {
                _state.ChangeFlags(BindingStates.Modified, true);

                // If required, update data source every time control property changes.
                // NOTE: We need modified=true to be set both before pulling data
                // (so that pull will work) and afterwards (so that validation will
                // still occur later on).
                if (DataSourceUpdateMode == DataSourceUpdateMode.OnPropertyChanged)
                {
                    PullData(reformat: false);
                    _state.ChangeFlags(BindingStates.Modified, true);
                }
            }
        }

        /// <summary>
        ///  Event handler for the Control.Validating event on the control that we are bound to.
        ///
        ///  If value in control has changed, we want to send that value back up to the data source
        ///  when the control undergoes validation (eg. on loss of focus). If an error occurs, we
        ///  will set e.Cancel=true to make validation fail and force focus to remain on the control.
        ///
        ///  NOTE: If no error occurs, we MUST leave e.Cancel alone, to respect any value put in there
        ///  by event handlers high up the event chain.
        /// </summary>
        private void Target_Validate(object? sender, CancelEventArgs e)
        {
            try
            {
                if (PullData(true))
                {
                    e.Cancel = true;
                }
            }
            catch
            {
                e.Cancel = true;
            }
        }

        [MemberNotNullWhen(true, nameof(_bindingManagerBase))]
        internal bool IsBindable =>
            BindableComponent is not null
            && !string.IsNullOrEmpty(PropertyName)
            && DataSource is not null
            && _bindingManagerBase is not null;

        internal void UpdateIsBinding()
        {
            bool newBound = IsBindable && ComponentCreated && _bindingManagerBase.IsBinding;
            if (IsBinding != newBound)
            {
                IsBinding = newBound;
                BindTarget(newBound);
                if (IsBinding)
                {
                    if (_controlUpdateMode == ControlUpdateMode.Never)
                    {
                        PullData(reformat: false, force: true);
                    }
                    else
                    {
                        PushData();
                    }
                }
            }
        }
    }
}
