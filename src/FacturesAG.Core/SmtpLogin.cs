using System.Net.Security;
using System.Net.Sockets;
using System.Text;

namespace FacturesAG.Core;

/// <summary>
/// Vérifie l'adresse et le mot de passe auprès du serveur d'envoi avant l'envoi. Nécessaire parce que le client
/// SMTP de .NET, quand Gmail refuse le mot de passe, continue sans connexion : Gmail coupe alors la ligne et l'erreur
/// obtenue (« connexion fermée ») ressemble à un problème d'Internet. Ici, la réponse exacte de Gmail est rapportée.
/// </summary>
public static class SmtpLogin
{
    public static async Task CheckAsync(MailServer server, string user, string password, CancellationToken cancel = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        using var tcp = new TcpClient();
        try { await tcp.ConnectAsync(server.Host, server.Port, ct); }
        catch (Exception e) when (e is SocketException or OperationCanceledException)
        {
            throw new UserException($"Impossible de joindre {server.Host} (port {server.Port}). Vérifiez votre connexion Internet, " +
                                    $"ou un antivirus ou pare-feu qui bloquerait l'envoi de courriels.\n\nDétail : {e.Message}");
        }
        Stream stream = tcp.GetStream();
        try
        {
            await ExpectAsync(stream, "220", ct);
            await CommandAsync(stream, "EHLO factures-ag", "250", ct);
            if (server.Ssl)
            {
                await CommandAsync(stream, "STARTTLS", "220", ct);
                var ssl = new SslStream(stream);
                await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = server.Host }, ct);
                stream = ssl;
                await CommandAsync(stream, "EHLO factures-ag", "250", ct);
            }
            await CommandAsync(stream, "AUTH LOGIN", "334", ct);
            await CommandAsync(stream, Convert.ToBase64String(Encoding.UTF8.GetBytes(user)), "334", ct);
            var (code, text) = await SendAsync(stream, Convert.ToBase64String(Encoding.UTF8.GetBytes(password)), ct);
            if (code != "235")
                throw new UserException("Gmail a refusé l'adresse ou le mot de passe d'application :\n" +
                                        $"  adresse utilisée : {user}\n  réponse de Gmail : {text}\n\n" +
                                        "Vérifiez dans Réglages → Envoi par courriel : l'adresse Gmail d'envoi (vide = votre « Courriel ») " +
                                        "et le mot de passe d'application de 16 lettres créé pour CETTE adresse Gmail " +
                                        "(ce n'est pas votre mot de passe Gmail habituel ; la validation en deux étapes doit être activée).");
            try { await SendAsync(stream, "QUIT", ct); } catch (Exception) { }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or System.Security.Authentication.AuthenticationException)
        {
            throw new UserException($"La connexion avec {server.Host} a échoué. Vérifiez votre connexion Internet, ou un antivirus " +
                                    $"qui analyserait les courriels envoyés.\n\nDétail : {e.Message}");
        }
        finally { if (stream is SslStream s) await s.DisposeAsync(); }
    }

    private static async Task CommandAsync(Stream stream, string command, string expected, CancellationToken ct)
    {
        var (code, text) = await SendAsync(stream, command, ct);
        if (code != expected)
            throw new UserException($"Réponse inattendue du serveur d'envoi à « {command.Split(' ')[0]} » : {text}");
    }

    private static async Task<(string Code, string Text)> SendAsync(Stream stream, string command, CancellationToken ct)
    {
        await stream.WriteAsync(Encoding.ASCII.GetBytes(command + "\r\n"), ct);
        await stream.FlushAsync(ct);
        return await ReadReplyAsync(stream, ct);
    }

    private static async Task ExpectAsync(Stream stream, string expected, CancellationToken ct)
    {
        var (code, text) = await ReadReplyAsync(stream, ct);
        if (code != expected) throw new UserException($"Le serveur d'envoi a refusé la connexion : {text}");
    }

    /// <summary>Lit une réponse SMTP complète (lignes « 250-… » puis « 250 … »), octet par octet pour ne rien lire de trop.</summary>
    private static async Task<(string Code, string Text)> ReadReplyAsync(Stream stream, CancellationToken ct)
    {
        var lines = new List<string>();
        var one = new byte[1];
        while (true)
        {
            var line = new StringBuilder();
            while (true)
            {
                if (await stream.ReadAsync(one, ct) == 0) throw new IOException("Le serveur a fermé la connexion.");
                if (one[0] == '\n') break;
                if (one[0] != '\r') line.Append((char)one[0]);
            }
            var l = line.ToString();
            lines.Add(l);
            if (l.Length < 4 || l[3] != '-')
                return (l.Length >= 3 ? l[..3] : l, string.Join(" ", lines.Select(x => x.Length > 4 ? x[4..] : x)).Trim());
        }
    }
}
