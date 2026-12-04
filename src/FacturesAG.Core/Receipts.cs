using QuestPDF.Fluent;

namespace FacturesAG.Core;

/// <summary>
/// Reçus PDF (stationnement) : copiés dans le dossier « Reçus » des données, puis ajoutés comme pages
/// à la fin du PDF de la facture (un seul fichier pour le client).
/// </summary>
public static class Receipts
{
    public const string FolderName = "Reçus";

    /// <summary>
    /// Copie un reçu PDF dans le dossier des reçus et retourne le nom de la copie (gardé avec la ligne). La copie reste
    /// même si l'original est supprimé. Un fichier qui n'est pas un PDF lisible est refusé.
    /// </summary>
    public static string Import(string sourceFile, string receiptsDir, DateTime? now = null)
    {
        var bytes = Check(sourceFile);
        Directory.CreateDirectory(receiptsDir);
        var stem = string.Concat(Path.GetFileNameWithoutExtension(sourceFile).Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-'));
        if (stem.Length > 60) stem = stem[..60];
        var prefix = (now ?? DateTime.Now).ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var name = $"{prefix}_{stem}.pdf";
        for (var i = 2; File.Exists(Path.Combine(receiptsDir, name)); i++) name = $"{prefix}_{stem}-{i}.pdf";
        File.WriteAllBytes(Path.Combine(receiptsDir, name), bytes);
        return name;
    }

    /// <summary>Vérifie qu'un fichier est un PDF qui pourra être ajouté à la facture ; retourne son contenu.</summary>
    public static byte[] Check(string sourceFile)
    {
        if (!File.Exists(sourceFile)) throw new UserException($"Reçu introuvable : « {sourceFile} ».");
        var bytes = File.ReadAllBytes(sourceFile);
        if (bytes.Length < 5 || System.Text.Encoding.ASCII.GetString(bytes, 0, 5) != "%PDF-")
            throw new UserException($"« {Path.GetFileName(sourceFile)} » n'est pas un fichier PDF.");
        try { Merge([bytes]); }
        catch (Exception e)
        {
            throw new UserException($"Le PDF « {Path.GetFileName(sourceFile)} » ne peut pas être lu (fichier abîmé ou protégé par mot de passe).\n\nDétail : {e.Message}");
        }
        return bytes;
    }

    /// <summary>PDF de la facture suivi des reçus de ses lignes, dans l'ordre des lignes.</summary>
    public static byte[] InvoiceWithReceipts(InvoiceDetail inv, IReadOnlyDictionary<string, string> settings, string receiptsDir)
    {
        var pdf = InvoicePdf.Generate(inv, settings);
        var files = inv.Lines.Where(l => !string.IsNullOrEmpty(l.Receipt)).Select(l => Path.Combine(receiptsDir, l.Receipt!)).ToList();
        if (files.Count == 0) return pdf;
        var missing = files.FirstOrDefault(f => !File.Exists(f));
        if (missing is not null)
            throw new UserException($"Le reçu « {Path.GetFileName(missing)} » est introuvable dans le dossier « {FolderName} » de vos données.");
        try { return Merge([pdf, .. files.Select(File.ReadAllBytes)]); }
        catch (Exception e) when (e is not UserException)
        {
            throw new UserException($"Impossible d'ajouter les reçus à la fin de la facture.\n\nDétail : {e.Message}");
        }
    }

    /// <summary>
    /// Assemble des PDF bout à bout (qpdf, par QuestPDF). Passe par des fichiers temporaires aux noms simples,
    /// parce que la bibliothèque native gère mal les accents dans les chemins.
    /// </summary>
    public static byte[] Merge(IReadOnlyList<byte[]> pdfs)
    {
        var dir = Path.Combine(Path.GetTempPath(), "FacturesAG-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var paths = pdfs.Select((b, i) => { var p = Path.Combine(dir, $"{i}.pdf"); File.WriteAllBytes(p, b); return p; }).ToList();
            var op = DocumentOperation.LoadFile(paths[0]);
            foreach (var p in paths.Skip(1)) op = op.MergeFile(p);
            var output = Path.Combine(dir, "resultat.pdf");
            op.Save(output);
            return File.ReadAllBytes(output);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
