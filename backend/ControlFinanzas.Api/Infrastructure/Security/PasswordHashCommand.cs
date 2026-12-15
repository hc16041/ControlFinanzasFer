namespace ControlFinanzas.Api.Infrastructure.Security;

public static class PasswordHashCommand
{
    public static void Run()
    {
        if (Console.IsInputRedirected)
        {
            throw new InvalidOperationException("Password hashing requires an interactive terminal.");
        }

        Console.Write("Password: ");
        var password = ReadHiddenPassword();
        Console.WriteLine();
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Password cannot be empty.");
        }

        Console.WriteLine(PasswordHashing.Hash(password));
    }

    private static string ReadHiddenPassword()
    {
        var characters = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (characters.Count > 0)
                {
                    characters.RemoveAt(characters.Count - 1);
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                characters.Add(key.KeyChar);
            }
        }

        return new string(characters.ToArray());
    }
}
