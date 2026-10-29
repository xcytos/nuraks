using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NurAks.Wallpaper.Host;

/// <summary>
/// Entry point for the NurAks.Wallpaper.Host proof of concept.
///
/// Demonstrates:
/// 1. Desktop attachment via 0x052C to Progman → WorkerW discovery
/// 2. Win2D CanvasSwapChain (flip-model) GPU rendering
/// 3. Continuous 60 FPS animation — NO GetPixelBytes, NO BMP export, NO IDesktopWallpaper
///
/// Usage:
///   NurAks.WallpaperHost.exe           — run wallpaper
///   NurAks.WallpaperHost.exe --diag    — print desktop topology diagnostics
///   NurAks.WallpaperHost.exe --test    — render test scene only (no desktop attach)
/// </summary>
internal class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--diag"))
        {
            DiagDesktopTopology();
            return;
        }

        bool testMode = args.Contains("--test");

        // Query primary monitor dimensions
        int screenW = GetSystemMetrics(0 /* SM_CXSCREEN */);
        int screenH = GetSystemMetrics(1 /* SM_CYSCREEN */);
        if (screenW <= 0) screenW = 1920;
        if (screenH <= 0) screenH = 1080;

        var renderTimer = Stopwatch.StartNew();
        var hostStart = Stopwatch.StartNew();

        DesktopLayerHost? desktopLayer = null;

        try
        {
            if (!testMode)
            {
                desktopLayer = new DesktopLayerHost(screenW, screenH, "NurAks.WallpaperHost");
                if (!desktopLayer.IsAttached)
                {
                    Console.Error.WriteLine("[Host] WARNING: Desktop attachment failed — running in test window mode");
                    desktopLayer.Dispose();
                    desktopLayer = null;
                }
                else
                {
                    Console.WriteLine($"[Host] Attached to desktop (topology: {desktopLayer.Topology})");
                }
            }

            var hwnd = desktopLayer?.WindowHandle ?? CreateTestWindow(screenW, screenH);
            Console.WriteLine($"[Host] HWND: {hwnd.ToInt64():X}, Screen: {screenW}x{screenH}");

            // Initialize GPU renderer (Win2D CanvasSwapChain — flip-model)
            var renderer = new SwapChainRenderer();
            renderer.Initialize(hwnd, screenW, screenH);

            // Try loading the existing hex-ring shader from NurAks.Core shaders/
            // Uses LoadShaderFromFile for direct .cso access (same bytecode as PixelShaderEffect)
            try
            {
                string shaderPath = Path.Combine(AppContext.BaseDirectory, "Shaders", "geo-hexring.cso");

                if (File.Exists(shaderPath))
                {
                    renderer.LoadShaderFromFile(shaderPath);
                    Console.WriteLine($"[Host] Shader loaded: geo-hexring.cso from {shaderPath}");
                }
                else
                {
                    Console.WriteLine("[Host] Shader not found — using fallback renderer");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Host] Shader load failed ({ex.Message}) — using fallback renderer");
            }            Console.WriteLine("[Host] Rendering — Ctrl+C to exit");

            var targetFrame = TimeSpan.FromMilliseconds(1000.0 / 60);
            long frameCount = 0;
            double lastFpsUpdate = 0;
            bool running = true;

            Console.CancelKeyPress += (s, e) => { running = false; e.Cancel = true; };

            while (running)
            {
                var frameSw = Stopwatch.StartNew();

                float t = (float)renderTimer.Elapsed.TotalSeconds;

                if (renderer.IsInitialized)
                    renderer.RenderFrame(t);

                frameCount++;
                double elapsed = renderTimer.Elapsed.TotalSeconds;
                if (elapsed - lastFpsUpdate >= 2.0)
                {
                    double fps = frameCount / (elapsed - lastFpsUpdate);
                    Console.WriteLine($"[Host] {fps:F1} FPS | Runtime: {hostStart.Elapsed.TotalSeconds:F0}s");
                    frameCount = 0;
                    lastFpsUpdate = elapsed;
                }

                frameSw.Stop();
                var sleep = targetFrame - frameSw.Elapsed;
                if (sleep > TimeSpan.Zero)
                    Thread.Sleep(sleep);

                if (testMode && renderTimer.Elapsed.TotalSeconds > 5)
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Host] FATAL: {ex}");
        }
        finally
        {
            Console.WriteLine($"[Host] Shutting down (runtime: {hostStart.Elapsed.TotalSeconds:F1}s)...");
            desktopLayer?.Dispose();
            DesktopLayerHost.Detach();
            Console.WriteLine("[Host] Desktop restored, exiting.");
        }
    }

    private static IntPtr CreateTestWindow(int width, int height)
    {
        string className = "NurAksWallpaperHost_Test_" + Guid.NewGuid().ToString("N")[..8];
        IntPtr hInstance = GetModuleHandle(IntPtr.Zero);
        var wndClass = new NativeMethods.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
            style = NativeMethods.CS_VREDRAW | NativeMethods.CS_HREDRAW,
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_testWndProc),
            hInstance = hInstance,
            lpszClassName = className,
            hbrBackground = (IntPtr)4 // COLOR_WINDOW+1
        };
        NativeMethods.RegisterClassEx(ref wndClass);

        IntPtr hwnd = NativeMethods.CreateWindowEx(0, className, "NurAks.PoC (test mode)",
            NativeMethods.WS_POPUP | NativeMethods.WS_VISIBLE,
            100, 100, width, height,
            IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);

        return hwnd;
    }

    private static readonly NativeMethods.WndProcDelegate _testWndProc = (hWnd, msg, wParam, lParam) =>
    {
        if (msg == NativeMethods.WM_DESTROY) NativeMethods.PostQuitMessage(0);
        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    };

    private static void DiagDesktopTopology()
    {
        Console.WriteLine("=== Desktop Topology Diagnostics ===");

        IntPtr progman = NativeMethods.FindWindow("Progman", null);
        Console.WriteLine($"Progman HWND: {(progman == IntPtr.Zero ? "NOT FOUND" : progman.ToInt64().ToString("X"))}");

        if (progman != IntPtr.Zero)
        {
            nint exStyle = NativeMethods.GetWindowLongPtr(progman, NativeMethods.GWL_EXSTYLE);
            bool noRedirect = (exStyle & NativeMethods.WS_EX_NOREDIRECTIONBITMAP) != 0;
            Console.WriteLine($"Progman ExStyle: 0x{exStyle:X8}");
            Console.WriteLine($"WS_EX_NOREDIRECTIONBITMAP: {(noRedirect ? "YES (Win11 24H2+ Raised)" : "NO (Classic)")}");
        }

        int w = GetSystemMetrics(0);
        int h = GetSystemMetrics(1);
        Console.WriteLine($"Primary monitor: {w}x{h}");

        Console.WriteLine("\nAttachment plan:");
        if (progman != IntPtr.Zero)
        {
            Console.WriteLine("1. SendMessage(Progman, 0x052C, 1, 0) → spawn WorkerW");
            Console.WriteLine("2. Find empty WorkerW (no SHELLDLL_DefView child)");
            Console.WriteLine("3. SetParent(HWND, WorkerW_or_Progman)");
            Console.WriteLine("4. SetWindowPos(HWND, HWND_BOTTOM, ...)");
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetModuleHandle(IntPtr lpModuleName);
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int nExitCode);
}
