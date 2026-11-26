using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-258, his words: "when I remove something, the undo does not bring it back, and undoes a belt I did before instead."
    public class UndoHoldTests
    {
        // An undo entry reduced to what Holds looks at.
        sealed class Entry { public int tiles; public bool underWay; public int goneMissing; public bool Holds() => UndoHold.Holds(tiles, 0, false, underWay, goneMissing); }

        [Fact]
        public void A_finished_take_down_is_the_next_undo_and_the_belt_laid_before_it_waits_for_the_one_after()
        {
            var undo = new UndoPlan<Entry>();
            var belt = new Entry { tiles = 3 };                  // a belt laid first
            var takeDown = new Entry { goneMissing = 1 };        // then a building taken down, the take down has finished: the building is gone
            undo.Add(belt); undo.Add(takeDown);
            Assert.Same(takeDown, undo.Take(e => e.Holds()));    // the first undo brings the building back
            Assert.Same(belt, undo.Take(e => e.Holds()));        // only the next one reaches the belt
        }

        [Fact]
        public void A_take_down_still_under_way_is_called_off_first_too()
        {
            var undo = new UndoPlan<Entry>();
            var belt = new Entry { tiles = 2 };
            var takeDown = new Entry { underWay = true };
            undo.Add(belt); undo.Add(takeDown);
            Assert.Same(takeDown, undo.Take(e => e.Holds()));
        }

        [Fact]
        public void A_take_down_whose_thing_is_back_holds_nothing_and_is_passed_over()
        {
            var undo = new UndoPlan<Entry>();
            var belt = new Entry { tiles = 2 };
            var backAlready = new Entry();                       // undone once already: nothing gone, nothing under way
            undo.Add(belt); undo.Add(backAlready);
            Assert.Same(belt, undo.Take(e => e.Holds()));
        }
    }
}
