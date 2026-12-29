using System.Text;
using RetroDeepInventory.Web;

namespace RetroDeepInventory.Desktop;

internal sealed class ConsoleTerminal : ITerminal
{
    public void Write(string line) => Console.WriteLine(line);

    public void WriteError(string line) => Console.Error.WriteLine(line);

    public string? ReadSecret(string label)
    {
        // Un script peut donner le mot de passe par l'entrée standard.
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        Console.Write(label + " : ");
        var secret = new StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                secret.Length = Math.Max(0, secret.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                secret.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return secret.ToString();
    }
}
