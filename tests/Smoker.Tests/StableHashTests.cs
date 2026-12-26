using Smoker.Client;
using Xunit;

namespace Smoker.Tests;

public class StableHashTests
{
    [Fact]
    public void The_same_text_gives_the_same_number_at_every_start()
    {
        Assert.Equal(unchecked((int)0x811C9DC5), StableHash.Of(""));
        Assert.Equal(unchecked((int)0xE40C292C), StableHash.Of("a"));       // FNV-1a's published value
    }

    [Fact]
    public void A_resized_box_gets_another_icon() => Assert.NotEqual(StableHash.Of("|robusto_wide|3x2"), StableHash.Of("|robusto_wide|2x1"));
}
