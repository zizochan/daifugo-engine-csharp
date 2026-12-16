namespace Zizo.Daifugo
{
    // シャッフルなどに使う乱数源。テストで結果を固定したい場合に差し替えられるようにインターフェース化する
    public interface IRandomSource
    {
        // 0 以上 exclusiveMax 未満の整数を返す
        int Next(int exclusiveMax);
    }
}
