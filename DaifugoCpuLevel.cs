namespace Zizo.Daifugo
{
    // CPU の強さ（DaifugoCpuStrategy が、スコアをつけた手のどれを選ぶか）
    public enum DaifugoCpuLevel
    {
        // スコアの低い手を選びやすい（反則上がりになる手は避ける）
        Weak,

        // スコアの高い手を選びやすいが、ときどき他の手も選ぶ
        Normal,

        // いつもスコアが一番高い手を選ぶ
        Strong,
    }
}
