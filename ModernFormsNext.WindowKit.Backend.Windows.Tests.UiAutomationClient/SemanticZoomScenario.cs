using System.Windows.Automation;

internal static class SemanticZoomScenario
{
    internal static int Run(string handle, bool localized)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        Exercise("zoom.contacts", "Letter Z", "Zoe");
        Exercise("zoom.archive", "Year 2025", "Report 2025-01");
        Console.WriteLine("PASS contacts and archive");
        return 0;

        void Exercise(string id, string group, string record)
        {
            var zoom = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id))
                ?? throw new InvalidOperationException("Missing " + id);
            AutomationElement Named(AutomationElement parent, string name) =>
                parent.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.NameProperty, name))
                ?? throw new InvalidOperationException("Missing " + name);
            void Invoke(AutomationElement item) => ((InvokePattern)item.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            _ = Named(zoom, localized ? "Szczegóły" : "Detail");
            Invoke(Named(zoom, localized ? "Przegląd" : "Overview"));
            var groups = Named(zoom, "Groups");
            var last = TreeWalker.RawViewWalker.GetLastChild(groups);
            ((ScrollItemPattern)last.GetCurrentPattern(ScrollItemPattern.Pattern)).ScrollIntoView();
            if (last.Current.Name != group || last.Current.IsOffscreen)
                throw new InvalidOperationException("Missing visible group " + group);
            Invoke(last);
            var records = Named(zoom, "Records");
            var selected = ((SelectionPattern)records.GetCurrentPattern(SelectionPattern.Pattern)).Current.GetSelection().Single();
            if (selected.Current.Name != record || selected.Current.IsOffscreen || !selected.Current.HasKeyboardFocus)
                throw new InvalidOperationException("Expected a visible selected and focused " + record);
            if (zoom.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.NameProperty, "Groups")) is not null)
                throw new InvalidOperationException("Inactive group collection still exposed.");
        }
    }
}
