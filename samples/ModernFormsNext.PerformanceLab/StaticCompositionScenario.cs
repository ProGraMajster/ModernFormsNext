namespace ModernFormsNext.PerformanceLab;

/// <summary>Forces full Form paints after the managed control tree stops changing.</summary>
internal sealed class StaticCompositionScenario : BenchmarkScenario
{
    internal override string Id => "composition-static";
    internal override string WorkloadVersion => "s02g1-static-form-80-labels-v1";

    internal override Control CreateContent()
    {
        var grid = new FlowLayoutPanel { Dock = DockStyle.Fill };
        grid.SuspendLayout();
        for (int item = 0; item < 80; item++)
            grid.Controls.Add(new Label { Text = $"Static item {item:D2}", Width = 110, Height = 32 });
        grid.ResumeLayout();
        return grid;
    }

    internal override void Begin(BenchmarkRun run)
    {
        int step = 0;
        run.Schedule(16, Warm);
        void Warm()
        {
            if (++step < 8) {
                run.Window.Invalidate();
                return;
            }

            step = 0;
            run.BeginMeasurement();
            run.Schedule(16, Measure);
        }

        void Measure()
        {
            run.Window.Invalidate();
            if (++step < 96)
                return;

            run.SetWorkloadUpdates(step);
            run.Schedule(80, () => run.Complete());
        }
    }
}
