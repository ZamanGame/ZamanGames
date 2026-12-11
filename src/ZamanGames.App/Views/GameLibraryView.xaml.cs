using System.Windows.Controls;

namespace ZamanGames.App.Views;

/// <summary>
/// Game library screen. Phase 3 wires the search box, the console filter, the sort order and the
/// scan progress bar to the library service; the layout is final.
/// </summary>
public partial class GameLibraryView : UserControl
{
    public GameLibraryView()
    {
        InitializeComponent();
    }
}
