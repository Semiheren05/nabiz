using Nabiz.Core;
namespace Nabiz.Core.Tests;

public class LinkStatsTests
{
    [Fact]
    public void Duzgun_olcumler()
        => Assert.Equal(new LinkStats(20, 10, 0), LinkStats.From([10, 20, 30]));

    [Fact]
    public void Kayip_dalgalanmayi_bozmaz()
        => Assert.Equal(new LinkStats(30, 10, 0.25), LinkStats.From([10, null, 30, 40]));

    [Fact]
    public void Hic_cevap_yok()
        => Assert.Equal(new LinkStats(null, null, 1), LinkStats.From([null, null]));

    [Fact]
    public void Cift_sayida_ortanca_ikisinin_ortasidir()
        => Assert.Equal(15, LinkStats.From([10, 20]).MedianMs);
}
