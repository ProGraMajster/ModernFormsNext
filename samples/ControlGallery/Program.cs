using System;
using ModernFormsNext;

namespace ControlGallery
{
    public class Program
    {
        [STAThread]
        static void Main (string[] args)
        {
            // Auto is the default and currently selects Software. Configure before creating
            // a Form; use --software for explicit CPU rendering and diagnostic comparisons.
        bool software = args.Contains("--software");
        bool openGl = !software && args.Contains("--opengl");
        Application.ConfigureRendering(new RenderingOptions {
                Mode = software ? RenderingMode.Software : openGl ? RenderingMode.Hardware : RenderingMode.Auto,
                HardwareBackend = openGl ? HardwareRenderingBackend.OpenGL : HardwareRenderingBackend.Auto,
                FallbackPolicy = RenderingFallbackPolicy.Software
            });
            Application.Run (new MainForm ());
        }
    }
}
