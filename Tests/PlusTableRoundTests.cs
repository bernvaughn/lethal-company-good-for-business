using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PlusTableRoundTests
    {
        private const TableRoundEvents None = TableRoundEvents.None;

        [Fact]
        public void The_first_poll_is_silent()
        {
            var r = new PlusTableRound();
            Assert.Equal(None, r.Update(true, 7, false, 25, 100, 90));
            Assert.Equal(None, r.Update(false, 7, false, 25, 100, 90.2));
        }

        [Fact]
        public void A_one_shot_table_gives_start_then_running_then_one_result()
        {
            var r = new PlusTableRound();
            r.Update(true, 1, false, 0, 0, 10);
            Assert.Equal(TableRoundEvents.Start | TableRoundEvents.Running, r.Update(false, 2, false, 25, 13, 10.2));
            Assert.Equal(TableRoundEvents.Running, r.Update(false, 2, false, 25, 13, 11));
            Assert.Equal(TableRoundEvents.Running, r.Update(false, 2, false, 25, 13, 12.9));
            Assert.Equal(TableRoundEvents.Result, r.Update(false, 2, false, 25, 13, 13.1));
            Assert.Equal(None, r.Update(false, 2, false, 25, 13, 14));
        }

        [Fact]
        public void The_same_round_id_is_never_reported_twice()
        {
            var r = new PlusTableRound();
            r.Update(true, 1, false, 0, 0, 10);
            r.Update(false, 2, false, 25, 13, 10.2);
            r.Update(false, 2, false, 25, 13, 13.1);
            for (int i = 0; i < 5; i++) Assert.Equal(None, r.Update(false, 2, false, 25, 13, 14 + i));
        }

        [Fact]
        public void A_missing_busy_until_gives_start_and_result_together()
        {
            var r = new PlusTableRound();
            r.Update(true, 1, false, 0, 0, 10);
            Assert.Equal(TableRoundEvents.Start | TableRoundEvents.Result, r.Update(false, 2, false, 25, 0, 10.2));
        }

        [Fact]
        public void A_multi_step_round_is_unchanged()
        {
            var r = new PlusTableRound();
            r.Update(true, 1, false, 0, 0, 10);
            Assert.Equal(TableRoundEvents.Start | TableRoundEvents.Running, r.Update(false, 2, true, 25, 0, 10.2));
            Assert.Equal(TableRoundEvents.Running, r.Update(false, 2, true, 25, 0, 11));
            Assert.Equal(TableRoundEvents.Result, r.Update(false, 2, false, 25, 0, 12));
            Assert.Equal(None, r.Update(false, 2, false, 25, 0, 13));
        }

        [Fact]
        public void A_new_round_id_without_a_stake_is_not_a_round()
        {
            var r = new PlusTableRound();
            r.Update(true, 1, false, 0, 0, 10);
            Assert.Equal(None, r.Update(false, 2, false, 0, 0, 10.2));
        }

        [Fact]
        public void Two_one_shot_rounds_in_a_row_are_two_rounds()
        {
            var r = new PlusTableRound();
            r.Update(true, 1, false, 0, 0, 10);
            r.Update(false, 2, false, 25, 13, 10.2);
            r.Update(false, 2, false, 25, 13, 13.1);
            Assert.Equal(TableRoundEvents.Start | TableRoundEvents.Running, r.Update(false, 3, false, 25, 17, 14));
        }
    }
}
