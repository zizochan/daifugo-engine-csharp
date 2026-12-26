namespace Zizo.Daifugo
{
    // 奇数・偶数（偶奇場で、場に出せるカードを決める）。数字は A = 1、J = 11、Q = 12、K = 13 として数える
    public enum DaifugoParity
    {
        // 奇数（A・3・5・7・9・J・K）
        Odd,

        // 偶数（2・4・6・8・10・Q）
        Even,
    }
}
