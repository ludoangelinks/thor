using System.Windows;
using System.Windows.Controls;
using MremoteLP.Protocols;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Sftp;

/// <summary>Édition des droits Unix : cases rwx et valeur octale synchronisées.</summary>
public partial class ChmodWindow : FluentWindow
{
    private static readonly int[] Bits = [0x100, 0x80, 0x40, 0x20, 0x10, 0x8, 0x4, 0x2, 0x1];

    private readonly CheckBox[] _boxes;
    private readonly int _specialBits;
    private bool _syncing;

    public ChmodWindow(string name, int mode)
    {
        InitializeComponent();
        NameText.Text = name;
        _boxes = [C0, C1, C2, C3, C4, C5, C6, C7, C8];
        _specialBits = mode & 0xE00;
        Mode = mode & 0xFFF;
        SetBoxes(Mode);
        OctalBox.Text = PermissionsFormatter.ToOctal(Mode);
        foreach (var box in _boxes)
        {
            box.Checked += OnBoxChanged;
            box.Unchecked += OnBoxChanged;
        }

        OctalBox.TextChanged += OnOctalChanged;
    }

    /// <summary>Mode résultant (bits Unix).</summary>
    public int Mode { get; private set; }

    private void SetBoxes(int mode)
    {
        _syncing = true;
        for (var i = 0; i < 9; i++)
        {
            _boxes[i].IsChecked = (mode & Bits[i]) != 0;
        }

        _syncing = false;
    }

    private void OnBoxChanged(object sender, RoutedEventArgs e)
    {
        if (_syncing)
        {
            return;
        }

        var mode = _specialBits;
        for (var i = 0; i < 9; i++)
        {
            mode |= _boxes[i].IsChecked == true ? Bits[i] : 0;
        }

        Mode = mode;
        _syncing = true;
        OctalBox.Text = PermissionsFormatter.ToOctal(Mode);
        _syncing = false;
    }

    private void OnOctalChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing || !PermissionsFormatter.TryParseOctal(OctalBox.Text, out var mode))
        {
            return;
        }

        Mode = mode;
        SetBoxes(mode);
    }

    private void OnApply(object sender, RoutedEventArgs e)
    {
        if (!PermissionsFormatter.TryParseOctal(OctalBox.Text, out var mode))
        {
            OctalBox.BorderBrush = System.Windows.Media.Brushes.IndianRed;
            return;
        }

        Mode = mode;
        DialogResult = true;
    }
}
