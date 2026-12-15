using Dalamud.Plugin;
using ECommons;
using ECommons.Configuration;
using ECommons.SimpleGui;

namespace DresserTidy;

public sealed class Plugin : IDalamudPlugin
{
    public static Plugin P;
    public static Config C;

    public Executor Executor = new();
    public Scanner.Result Scan;

    public Plugin(IDalamudPluginInterface pi)
    {
        P = this;
        ECommonsMain.Init(pi, this);
        C = EzConfig.Init<Config>();
        Data.Load();
        EzConfigGui.Init(new MainWindow());
        EzCmd.Add("/tidy", (_, _) => EzConfigGui.Window.IsOpen ^= true, "DresserTidy ウィンドウを開く");
        Svc.Framework.Update += OnUpdate;
    }

    void OnUpdate(object _)
    {
        Executor.Tick();
    }

    public void DoScan()
    {
        Scan = Scanner.Scan();
    }

    public void Dispose()
    {
        Svc.Framework.Update -= OnUpdate;
        Executor.Stop();
        ECommonsMain.Dispose();
        P = null;
    }
}
