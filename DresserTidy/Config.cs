using ECommons.Configuration;

namespace DresserTidy;

public class Config : IEzConfig
{
    /// サーバーへの操作の間隔
    public int ActionDelayMs = 800;
    /// 注意フラグ付きも一覧で表示する
    public bool ShowRisky = true;
}
