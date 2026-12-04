using System.Windows;
using System.Windows.Controls;

namespace FacturesAG;

/// <summary>Petites fenêtres de saisie construites en code.</summary>
public static class Dialogs
{
    private static (Window Win, StackPanel Body) Frame(Window owner, string title)
    {
        var body = new StackPanel { Margin = new Thickness(20) };
        var win = new Window
        {
            Title = title, Owner = owner, Content = body, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, MinWidth = 380,
            Background = (System.Windows.Media.Brush)Application.Current.Resources["Surface"],
        };
        return (win, body);
    }

    private static UIElement Field(string label, FrameworkElement input)
    {
        var p = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        p.Children.Add(new TextBlock { Text = label, Style = (Style)Application.Current.Resources["FieldLabel"] });
        p.Children.Add(input);
        return p;
    }

    private static void Buttons(Window win, StackPanel body, string okLabel, Func<bool> onOk)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var cancel = new Button { Content = "Annuler", Style = (Style)Application.Current.Resources["Ghost"], IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
        var ok = new Button { Content = okLabel, Style = (Style)Application.Current.Resources["Primary"], IsDefault = true };
        ok.Click += (_, _) => { if (onOk()) win.DialogResult = true; };
        row.Children.Add(cancel);
        row.Children.Add(ok);
        body.Children.Add(row);
    }

    /// <summary>Nouvelle assemblée : entité, date, heure de début.</summary>
    /// <summary>Nouvelle assemblée : entité, date, heure de début, et adresse si elle est hybride ou en présentiel.</summary>
    public static (string Entity, DateTime Date, string Start, string Address)? NewLine(Window owner)
    {
        var (win, body) = Frame(owner, "Ajouter une assemblée");
        var entity = new TextBox { Width = 340 };
        var date = new DatePicker { SelectedDate = DateTime.Today };
        var start = new TextBox { Text = "18:30", Width = 100, HorizontalAlignment = HorizontalAlignment.Left };
        var address = new TextBox { Width = 340 };
        var startLabel = new TextBlock { Text = "Heure de début", Style = (Style)Application.Current.Resources["FieldLabel"] };
        body.Children.Add(Field("Entité juridique (ex. : SDC Les Jardins)", entity));
        body.Children.Add(Field("Date", date));
        body.Children.Add(Field("Adresse (seulement si hybride ou en présentiel)", address));
        var startField = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        startField.Children.Add(startLabel);
        startField.Children.Add(start);
        body.Children.Add(startField);
        // Avec une adresse : on tape l'heure annoncée, le début facturé est 1 h avant (déplacement).
        address.TextChanged += (_, _) => startLabel.Text = string.IsNullOrWhiteSpace(address.Text)
            ? "Heure de début" : "Heure de l'assemblée (le début facturé sera 1 h avant)";
        var error = new TextBlock { Foreground = (System.Windows.Media.Brush)Application.Current.Resources["Danger"], Margin = new Thickness(0, 0, 0, 8) };
        body.Children.Add(error);
        Buttons(win, body, "Ajouter", () =>
        {
            if (string.IsNullOrWhiteSpace(entity.Text)) { error.Text = "Entrez le nom de l'entité juridique."; return false; }
            if (date.SelectedDate is null) { error.Text = "Choisissez une date."; return false; }
            return true;
        });
        win.Loaded += (_, _) => entity.Focus();
        return win.ShowDialog() == true ? (entity.Text.Trim(), date.SelectedDate!.Value, start.Text, address.Text.Trim()) : null;
    }

    /// <summary>Ligne libre : catégorie, description, montant et date.</summary>
    public static (string Category, string Description, decimal Amount, DateTime Date)? FreeLine(Window owner, IEnumerable<string> categories)
    {
        var (win, body) = Frame(owner, "Ajouter une ligne libre");
        var category = new ComboBox { IsEditable = true, ItemsSource = categories.ToList(), Text = "Formation", Width = 340, Padding = new Thickness(6, 5, 6, 5) };
        var description = new TextBox { Width = 340 };
        var amount = new TextBox { Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
        var date = new DatePicker { SelectedDate = DateTime.Today };
        body.Children.Add(Field("Catégorie (choisissez ou tapez-en une nouvelle)", category));
        body.Children.Add(Field("Description (ex. : 1,5 heure de formation)", description));
        body.Children.Add(Field("Montant ($)", amount));
        body.Children.Add(Field("Date", date));
        var error = new TextBlock { Foreground = (System.Windows.Media.Brush)Application.Current.Resources["Danger"], Margin = new Thickness(0, 0, 0, 8) };
        body.Children.Add(error);
        decimal value = 0;
        Buttons(win, body, "Ajouter", () =>
        {
            var t = amount.Text.Trim().Replace(',', '.').Replace("$", "").Replace(" ", "");
            if (string.IsNullOrWhiteSpace(category.Text)) { error.Text = "Choisissez une catégorie."; return false; }
            if (string.IsNullOrWhiteSpace(description.Text)) { error.Text = "Entrez une description."; return false; }
            if (!decimal.TryParse(t, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out value) || value < 0)
            { error.Text = "Entrez un montant valide, par exemple 60 ou 60.00."; return false; }
            if (date.SelectedDate is null) { error.Text = "Choisissez une date."; return false; }
            return true;
        });
        win.Loaded += (_, _) => description.Focus();
        return win.ShowDialog() == true ? (category.Text.Trim(), description.Text.Trim(), value, date.SelectedDate!.Value) : null;
    }

    /// <summary>Paiement reçu : date et mode.</summary>
    public static (DateTime Date, string Method)? Payment(Window owner, string invoiceLabel)
    {
        var (win, body) = Frame(owner, $"Paiement · {invoiceLabel}");
        var date = new DatePicker { SelectedDate = DateTime.Today };
        var method = new ComboBox { ItemsSource = new[] { "Virement Interac", "Chèque", "Comptant", "Dépôt direct" }, SelectedIndex = 0, Padding = new Thickness(8, 5, 8, 5) };
        body.Children.Add(Field("Date du paiement", date));
        body.Children.Add(Field("Mode de paiement", method));
        Buttons(win, body, "Enregistrer", () => date.SelectedDate is not null);
        return win.ShowDialog() == true ? (date.SelectedDate!.Value, (string)method.SelectedItem) : null;
    }

    /// <summary>Un paiement de stationnement : montant (taxes incluses) et reçu PDF choisi sur l'ordinateur (ou null).</summary>
    public sealed record ParkingPayment(decimal Amount, string? ReceiptFile);

    /// <summary>
    /// Kilométrage et stationnement d'une assemblée hybride ou en présentiel : km aller et retour (déjà calculés si possible),
    /// modifiables, et un ou plusieurs paiements de stationnement avec leur reçu. Null : rien à ajouter.
    /// </summary>
    public static (decimal Out, decimal Back, List<ParkingPayment> Parking)? Kilometers(Window owner, string assembly, string address, FacturesAG.Core.RouteKm? computed, string note)
    {
        var (win, body) = Frame(owner, "Kilométrage et stationnement");
        body.Children.Add(new TextBlock { Text = assembly, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) });
        body.Children.Add(new TextBlock { Text = address, Style = (Style)Application.Current.Resources["Help"], Margin = new Thickness(0, 0, 0, 12) });
        var km = (decimal? v) => v is decimal d ? d.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "";
        var outBox = new TextBox { Text = km(computed?.Out), Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
        var backBox = new TextBox { Text = km(computed?.Back), Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
        body.Children.Add(Field("Km aller (domicile → assemblée)", outBox));
        body.Children.Add(Field("Km retour (assemblée → domicile)", backBox));
        body.Children.Add(new TextBlock { Text = note, Style = (Style)Application.Current.Resources["Help"], TextWrapping = TextWrapping.Wrap, MaxWidth = 420, Margin = new Thickness(0, 0, 0, 8) });
        var collectParking = ParkingEditor(win, body, startWithRow: false);
        var error = new TextBlock { Foreground = (System.Windows.Media.Brush)Application.Current.Resources["Danger"], Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
        body.Children.Add(error);
        decimal o = 0, b = 0;
        List<ParkingPayment> parking = [];
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var none = new Button { Content = "Rien à ajouter", Style = (Style)Application.Current.Resources["Ghost"], IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
        var ok = new Button { Content = "Ajouter à la facture", Style = (Style)Application.Current.Resources["Primary"], IsDefault = true };
        ok.Click += (_, _) =>
        {
            if (!ParseAmount(outBox.Text, out o) || !ParseAmount(backBox.Text, out b)) { error.Text = "Entrez les km, par exemple 19.5 (0 s'il n'y en a pas)."; return; }
            if (collectParking(out parking) is string problem) { error.Text = problem; return; }
            win.DialogResult = true;
        };
        row.Children.Add(none);
        row.Children.Add(ok);
        body.Children.Add(row);
        win.Loaded += (_, _) => outBox.Focus();
        return win.ShowDialog() == true ? (o, b, parking) : null;
    }

    /// <summary>Stationnement ajouté plus tard à une assemblée : un ou plusieurs paiements avec leur reçu.</summary>
    public static List<ParkingPayment>? Parking(Window owner, string assembly)
    {
        var (win, body) = Frame(owner, "Stationnement");
        body.Children.Add(new TextBlock { Text = assembly, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) });
        var collect = ParkingEditor(win, body, startWithRow: true);
        var error = new TextBlock { Foreground = (System.Windows.Media.Brush)Application.Current.Resources["Danger"], Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
        body.Children.Add(error);
        List<ParkingPayment> parking = [];
        Buttons(win, body, "Ajouter à la facture", () =>
        {
            if (collect(out parking) is string problem) { error.Text = problem; return false; }
            if (parking.Count == 0) { error.Text = "Ajoutez au moins un paiement."; return false; }
            return true;
        });
        return win.ShowDialog() == true ? parking : null;
    }

    private delegate string? ParkingCollector(out List<ParkingPayment> payments);

    private static bool ParseAmount(string text, out decimal value) =>
        decimal.TryParse(text.Trim().Replace(',', '.').Replace("$", "").Replace(" ", ""), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out value) && value >= 0;

    /// <summary>
    /// Section « Stationnement » : une rangée par paiement (montant, reçu PDF, retirer) et « + Paiement de stationnement ».
    /// Retourne de quoi lire les paiements saisis (ou un message d'erreur).
    /// </summary>
    private static ParkingCollector ParkingEditor(Window win, StackPanel body, bool startWithRow)
    {
        body.Children.Add(new TextBlock { Text = "Stationnement", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
        body.Children.Add(new TextBlock
        {
            Text = "Montant payé, taxes incluses, et son reçu PDF. Les reçus sont ajoutés à la fin du PDF de la facture.",
            Style = (Style)Application.Current.Resources["Help"], TextWrapping = TextWrapping.Wrap, MaxWidth = 420, Margin = new Thickness(0, 0, 0, 6),
        });
        var rows = new StackPanel();
        body.Children.Add(rows);
        var entries = new List<(TextBox Amount, Func<string?> File)>();

        void AddRow()
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var amount = new TextBox { Width = 90, VerticalContentAlignment = VerticalAlignment.Center };
            amount.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, "Montant du stationnement");
            string? file = null;
            var fileLabel = new TextBlock { Text = "aucun reçu", Style = (Style)Application.Current.Resources["Help"], VerticalAlignment = VerticalAlignment.Center, Width = 170, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 8, 0) };
            var choose = new Button { Content = "Joindre le reçu…", Style = (Style)Application.Current.Resources["Ghost"], Margin = new Thickness(0, 0, 4, 0) };
            choose.Click += (_, _) =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Reçu de stationnement (PDF)", Filter = "Reçu PDF (*.pdf)|*.pdf" };
                if (dlg.ShowDialog(win) != true) return;
                try { FacturesAG.Core.Receipts.Check(dlg.FileName); }
                catch (FacturesAG.Core.UserException ex)
                {
                    MessageBox.Show(win, ex.Message, "Reçu refusé", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                file = dlg.FileName;
                fileLabel.Text = "📎 " + System.IO.Path.GetFileName(file);
                fileLabel.ToolTip = file;
            };
            var remove = new Button { Content = "✕", Style = (Style)Application.Current.Resources["Ghost"], ToolTip = "Retirer ce paiement" };
            var entry = (amount, (Func<string?>)(() => file));
            remove.Click += (_, _) => { rows.Children.Remove(line); entries.Remove(entry); };
            line.Children.Add(new TextBlock { Text = "$", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            line.Children.Add(amount);
            line.Children.Add(fileLabel);
            line.Children.Add(choose);
            line.Children.Add(remove);
            rows.Children.Add(line);
            entries.Add(entry);
            amount.Focus();
        }

        var add = new Button { Content = "+ Paiement de stationnement", Style = (Style)Application.Current.Resources["Ghost"], HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
        add.Click += (_, _) => AddRow();
        body.Children.Add(add);
        if (startWithRow) win.Loaded += (_, _) => AddRow();

        return (out List<ParkingPayment> payments) =>
        {
            payments = [];
            foreach (var (amountBox, file) in entries)
            {
                if (amountBox.Text.Trim().Length == 0 && file() is null) continue; // rangée laissée vide
                if (!ParseAmount(amountBox.Text, out var value) || value <= 0)
                    return "Entrez le montant de chaque stationnement, par exemple 12.50.";
                payments.Add(new ParkingPayment(value, file()));
            }
            return null;
        };
    }

    /// <summary>Courriel de la facture, à relire avant l'envoi : destinataire, objet, message (modifiables).</summary>
    public static (string To, string Subject, string Body)? SendInvoice(Window owner, string invoiceLabel, string from,
        string to, string subject, string message, string attachmentName, Action openPdf)
    {
        var (win, body) = Frame(owner, $"Envoyer · {invoiceLabel}");
        var toBox = new TextBox { Text = to, Width = 520 };
        var subjectBox = new TextBox { Text = subject, Width = 520 };
        var messageBox = new TextBox { Text = message, Width = 520, Height = 200, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalContentAlignment = VerticalAlignment.Top };
        body.Children.Add(Field("De", new TextBlock { Text = from }));
        body.Children.Add(Field("À (plusieurs adresses : séparez-les par « ; »)", toBox));
        body.Children.Add(Field("Objet", subjectBox));
        body.Children.Add(Field("Message", messageBox));
        var attachment = new StackPanel { Orientation = Orientation.Horizontal };
        attachment.Children.Add(new TextBlock { Text = $"📎 {attachmentName}", VerticalAlignment = VerticalAlignment.Center });
        var view = new Button { Content = "Voir le PDF", Style = (Style)Application.Current.Resources["Ghost"], Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(10, 4, 10, 4) };
        view.Click += (_, _) => openPdf();
        attachment.Children.Add(view);
        body.Children.Add(Field("Pièce jointe", attachment));
        var error = new TextBlock { Foreground = (System.Windows.Media.Brush)Application.Current.Resources["Danger"], Margin = new Thickness(0, 0, 0, 8) };
        body.Children.Add(error);
        Buttons(win, body, "Envoyer", () =>
        {
            if (string.IsNullOrWhiteSpace(toBox.Text)) { error.Text = "Entrez l'adresse courriel du destinataire."; return false; }
            if (string.IsNullOrWhiteSpace(subjectBox.Text)) { error.Text = "Entrez un objet."; return false; }
            return true;
        });
        win.Loaded += (_, _) => (string.IsNullOrWhiteSpace(to) ? toBox : messageBox).Focus();
        return win.ShowDialog() == true ? (toBox.Text.Trim(), subjectBox.Text.Trim(), messageBox.Text) : null;
    }
}
