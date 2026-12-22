using System.Diagnostics;

namespace Benday.CommandsFramework.Tui.Model;

/// <summary>
/// Opens a web address in whatever the machine opens web addresses with.
/// </summary>
/// <remarks>
/// The address comes out of a cell of a table, which is to say out of whatever the command
/// read from wherever it read it. Handing arbitrary text to the operating system to "open"
/// would run a program if the text named one, so only an http or https address is ever
/// handed over.
/// </remarks>
public static class BrowserLauncher
{
    /// <summary>
    /// Is this text an address that is safe to open?
    /// </summary>
    /// <param name="address">The text</param>
    public static bool CanOpen(string? address)
    {
        if (string.IsNullOrWhiteSpace(address) == true)
        {
            return false;
        }

        if (Uri.TryCreate(address!.Trim(), UriKind.Absolute, out var uri) == false)
        {
            return false;
        }

        return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
    }

    /// <summary>
    /// Tries to open an address.
    /// </summary>
    /// <param name="address">The address</param>
    /// <returns>True when it was handed to the operating system</returns>
    public static bool TryOpen(string? address)
    {
        if (CanOpen(address) == false)
        {
            return false;
        }

        try
        {
            using var process = Process.Start(
                new ProcessStartInfo
                {
                    FileName = new Uri(address!.Trim()).AbsoluteUri,
                    UseShellExecute = true
                });

            return true;
        }
        catch
        {
            // a machine with no browser, or no desktop at all. The address is on screen.
            return false;
        }
    }
}
