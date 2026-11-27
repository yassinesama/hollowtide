using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-385: the card of a selected elevator reads its step, life, things a second and way from the interface's numbers.
    public class ElevatorCardPlanTests
    {
        [Fact] public void It_says_up() => Assert.Equal("Carries things up", ElevatorCardPlan.Way(true));
        [Fact] public void It_says_down() => Assert.Equal("Carries things down", ElevatorCardPlan.Way(false));
        [Fact] public void Life_is_the_number_now_of_the_full_one() => Assert.Equal("Life 90 of 120", ElevatorCardPlan.Life(90f, 120f));
        [Fact] public void Life_drops_the_decimals_it_does_not_need() => Assert.Equal("Life 7.5 of 10", ElevatorCardPlan.Life(7.5f, 10f));
        [Fact] public void The_rate_is_things_a_second_from_the_number() => Assert.Equal("3.3 things a second", ElevatorCardPlan.Rate(3.3333f));
        [Fact] public void One_a_second_is_singular() => Assert.Equal("1 thing a second", ElevatorCardPlan.Rate(1f));
        [Fact] public void A_plain_step_is_a_plain_elevator() => Assert.Equal("Belt elevator", ElevatorCardPlan.Title("Belt elevator", null));
        [Fact] public void A_step_names_the_elevator() => Assert.Equal("Plank belt elevator", ElevatorCardPlan.Title("Belt elevator", new UiStep { name = "Plank" }));
    }
}
