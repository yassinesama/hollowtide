using Hollowtide.UI;
using Xunit;

public class RefusalSoundTests
{
    [Theory]
    [InlineData("too_far", "refused_far")]
    [InlineData("too_far_at_night", "refused_far")]
    [InlineData("too_far_in_winter", "refused_far")]
    [InlineData("hero_dead", "refused_hero_down")]
    [InlineData("blocked", "refused")]
    [InlineData(null, "refused")]
    public void Each_refusal_has_its_sound(string reason, string sound) => Assert.Equal(sound, RefusalSound.Of(reason));
}
