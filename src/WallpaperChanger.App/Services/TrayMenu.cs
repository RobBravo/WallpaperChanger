using System.Windows.Forms;
using WallpaperChanger.App.ViewModels;

namespace WallpaperChanger.App.Services;

public static class TrayMenu
{
    public static ContextMenuStrip Create(MainViewModel viewModel, Action openWindow, Func<Task> exitApplication)
    {
        var pause = new ToolStripMenuItem(null, null, (_, _) => viewModel.TogglePauseCommand.Execute(null));
        var startup = new ToolStripMenuItem("Iniciar con Windows", null, (_, _) => viewModel.StartWithWindows = !viewModel.StartWithWindows);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir", null, (_, _) => openWindow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Siguiente fondo", null, (_, _) => viewModel.NextWallpaperCommand.Execute(null));
        menu.Items.Add(pause);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(startup);
        menu.Items.Add("Salir", null, async (_, _) => await exitApplication());

        viewModel.PropertyChanged += (_, _) => Update();
        Update();
        return menu;

        void Update()
        {
            pause.Text = viewModel.PauseActionText;
            startup.Checked = viewModel.StartWithWindows;
        }
    }
}
