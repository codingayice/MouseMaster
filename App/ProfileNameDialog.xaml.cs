using System.Windows;
using System.Windows.Input;

namespace MouseMasterStudio;

public partial class ProfileNameDialog : Window
{
    public string ResultName { get; private set; } = string.Empty;

    public ProfileNameDialog(string title, string initialText = "")
    {
        InitializeComponent();
        TxtPrompt.Text = title;
        TxtName.Text = initialText;
        TxtName.SelectAll();
        Loaded += (_, _) => TxtName.Focus();
    }

    private void TxtName_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Confirm();
        else if (e.Key == Key.Escape) { DialogResult = false; Close(); }
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e) => Confirm();
    private void BtnCancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }

    private void Confirm()
    {
        var txt = TxtName.Text.Trim();
        if (string.IsNullOrEmpty(txt)) return;
        ResultName = txt;
        DialogResult = true;
        Close();
    }
}
