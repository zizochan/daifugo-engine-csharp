namespace Zizo.Daifugo
{
    // CPU の強さ（DaifugoCpuStrategy が、スコアをつけた手のどれを選ぶか・場に出たカードを覚えているか）
    public enum DaifugoCpuLevel
    {
        // スコアの低い手を選びやすい（反則上がりになる手は避ける）
        // 場に出たカードを覚えないので、手のスコアも他の強さより大雑把になる（出尽くしたカードも、まだ誰かが持っていると考える）
        Weak,

        // スコアの高い手を選びやすいが、ときどき他の手も選ぶ
        Normal,

        // いつもスコアが一番高い手を選ぶ
        Strong,
    }
}
