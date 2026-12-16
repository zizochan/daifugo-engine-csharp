namespace Zizo.Daifugo
{
    // 出し方の形
    public enum PlayType
    {
        // 同じ数字のカード（1 枚出し、2 枚出し…）。ジョーカーは同じ数字の代わりになる
        Group,

        // 階段（同じスートで、数字が連続する 3 枚以上）。ジョーカーは抜けている数字の代わりになる
        Stairs,

        // エンペラー（スートが全て違う、数字が連続する 4 枚）。ジョーカーは抜けている数字・スートの代わりになる
        // DaifugoRuleSettings.IsEmperorEnabled が有効な時だけ出せる
        Emperor,
    }
}
