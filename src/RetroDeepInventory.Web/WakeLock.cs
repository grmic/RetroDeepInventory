using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RetroDeepInventory.Web;

/// <summary>
/// Empêche la veille automatique tant que le serveur fonctionne : un ordinateur en veille ne répond plus à personne.
/// L'écran peut s'éteindre, et une veille demandée par la personne reste possible.
/// </summary>
internal sealed class WakeLock : IDisposable
{
    private const string Reason = "RetroDeepInventory : serveur web";
    private const int SystemRequired = 1;

    private readonly Process? _caffeinate;
    private readonly SafeFileHandle? _request;

    private WakeLock(Process? caffeinate, SafeFileHandle? request) => (_caffeinate, _request) = (caffeinate, request);

    public bool IsActive => _caffeinate is { HasExited: false } || _request is { IsInvalid: false, IsClosed: false };

    /// <returns><see langword="null"/> si le système ne le permet pas. Sous Linux, la veille se règle dans le bureau.</returns>
    public static WakeLock? TryTake()
    {
        try
        {
            return OperatingSystem.IsMacOS() ? new WakeLock(StartCaffeinate(), null)
                : OperatingSystem.IsWindows() && AskWindows() is { } request ? new WakeLock(null, request)
                : null;
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        try
        {
            _caffeinate?.Kill();
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            // Déjà arrêté.
        }

        _caffeinate?.Dispose();

        // Windows retire la demande quand elle se ferme.
        _request?.Dispose();
    }

    /// <summary>Outil fourni par macOS. Il s'arrête aussi avec ce programme, même après un plantage.</summary>
    private static Process? StartCaffeinate() => Process.Start(new ProcessStartInfo(
        "/usr/bin/caffeinate", ["-i", "-w", Environment.ProcessId.ToString(CultureInfo.InvariantCulture)]) { UseShellExecute = false });

    private static SafeFileHandle? AskWindows()
    {
        var context = new ReasonContext { Flags = 1, Text = Reason };
        var request = PowerCreateRequest(ref context);
        if (!request.IsInvalid && PowerSetRequest(request, SystemRequired))
        {
            return request;
        }

        request.Dispose();
        return null;
    }

    /// <summary>Structure REASON_CONTEXT, avec la place de sa variante la plus longue.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ReasonContext
    {
        public uint Version;
        public uint Flags;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Text;
        public long Unused1;
        public long Unused2;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeFileHandle PowerCreateRequest(ref ReasonContext context);

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PowerSetRequest(SafeFileHandle request, int type);
}
