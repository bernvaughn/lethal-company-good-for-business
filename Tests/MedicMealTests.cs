using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using System.Linq;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MedicMealTests
    {
        private static EaterInfo Hurt(SlimeType kind = SlimeType.Porter) => new EaterInfo { Kind = kind, Grown = true, Health = 4, Full = 12, BiteHeal = 3, Place = MealPlace.Outdoors };

        [Fact] public void Heal_AddsThree_CappedAtFull()
        {
            Assert.Equal(7, MedicBites.HealedHealth(4, 3, 12));
            Assert.Equal(12, MedicBites.HealedHealth(11, 3, 12));
        }

        [Fact] public void Check_WholeAndTooSmall()
        {
            Assert.Equal(SlimeBiteVerdict.Whole, MedicMeal.Check(9, 1, 12, 12));
            Assert.Equal(SlimeBiteVerdict.TooSmall, MedicMeal.Check(1, 1, 4, 12));
            Assert.Equal(SlimeBiteVerdict.TooSmall, MedicMeal.Check(2, 2, 4, 12));
            Assert.Equal(SlimeBiteVerdict.Ok, MedicMeal.Check(2, 1, 4, 12));
            Assert.Equal(SlimeBiteVerdict.Ok, MedicMeal.Check(3, 2, 4, 12));
        }

        [Fact] public void Step_IsThePlayerStep()
        {
            Assert.Equal(1, MedicBites.HealthStep(4, 3));
            Assert.Equal(MedicBites.Check(SlimeType.Medic, true, 2, 2, 50, 100, false) == BiteVerdict.TooSmall,
                MedicMeal.Check(2, 2, 4, 12) == SlimeBiteVerdict.TooSmall);
        }

        [Fact] public void Edible_OnlyGrownTooBigLiveEnabledMedic()
        {
            Assert.True(MedicMeal.IsEdible(SlimeType.Medic, true, true, false, true));
            Assert.False(MedicMeal.IsEdible(SlimeType.Medic, true, false, false, true)); // door size
            Assert.False(MedicMeal.IsEdible(SlimeType.Medic, true, true, false, false)); // disabled
            Assert.False(MedicMeal.IsEdible(SlimeType.Medic, true, true, true, true));
            Assert.False(MedicMeal.IsEdible(SlimeType.Porter, true, true, false, true));
        }

        [Fact] public void Medic_NeverBitesMedic()
        {
            Assert.False(MedicMeal.WantsToEat(Hurt(SlimeType.Medic)));
            Assert.False(MedicMeal.CanEatFrom(5, 5));
            Assert.True(MedicMeal.WantsToEat(Hurt()));
        }

        [Fact] public void NeedsBite_Threshold()
        {
            Assert.False(MedicMeal.NeedsBite(11, 12, 3));
            Assert.False(MedicMeal.NeedsBite(10, 12, 3));
            Assert.True(MedicMeal.NeedsBite(9, 12, 3));
            Assert.False(MedicMeal.NeedsBite(3, 4, 3));
            Assert.True(MedicMeal.NeedsBite(1, 4, 3));
            Assert.False(MedicMeal.NeedsBite(12, 12, 3));
            Assert.False(MedicMeal.NeedsBite(12, 12, 0));
            Assert.True(MedicMeal.NeedsBite(11, 12, 0));
        }

        [Fact] public void EatOrder_MostHurtFirst_StableTies()
        {
            Assert.Equal(new[] { 3, 0, 1, 2 }, MedicMeal.EatOrder(new[] { (6, 12), (2, 4), (9, 12), (3, 12) }).ToArray());
            Assert.Equal(new[] { 0, 1, 2 }, MedicMeal.EatOrder(new[] { (6, 12), (3, 6), (6, 12) }).ToArray());
        }

        [Fact] public void CanGiveBite_NeedsOneHealthLeft()
        {
            Assert.True(MedicMeal.CanGiveBite(2, 1));
            Assert.False(MedicMeal.CanGiveBite(1, 1));
        }

        [Fact] public void PlayerBlocks_Rules()
        {
            Assert.True(MedicMeal.PlayerBlocks(new[] { (5.9f, 50, false) }));
            Assert.False(MedicMeal.PlayerBlocks(new[] { (6.1f, 50, false) }));
            Assert.False(MedicMeal.PlayerBlocks(new[] { (2f, 100, false) }));
            Assert.False(MedicMeal.PlayerBlocks(new[] { (2f, 0, true) }));
        }

        [Fact] public void Queue_OneAtATime()
        {
            var q = new MedicQueue();
            Assert.True(q.TryClaim(1, 10));
            Assert.True(q.TryClaim(1, 10));
            Assert.False(q.TryClaim(1, 11));
            Assert.Equal(10UL, q.HolderOf(1));
            q.Release(10);
            Assert.Null(q.HolderOf(1));
            Assert.True(q.TryClaim(1, 11));
            q.Prune(new System.Collections.Generic.HashSet<ulong> { 1 });
            Assert.Null(q.HolderOf(1));
        }

        [Fact] public void Reach_CountsRadii()
        {
            Assert.True(MedicMeal.InReach(3f, 2f, 1f, 0.5f));
            Assert.False(MedicMeal.InReach(3.6f, 2f, 1f, 0.5f));
            Assert.True(MedicMeal.InOrbitRange(40f, 40f));
            Assert.False(MedicMeal.InOrbitRange(40.1f, 40f));
            Assert.Equal(5f, MedicMeal.WaitRing(2f));
        }

        [Fact] public void WantsToEat_Refusals()
        {
            Assert.True(MedicMeal.WantsToEat(Hurt()));
            var e = Hurt(); e.Health = 12; Assert.False(MedicMeal.WantsToEat(e));
            e = Hurt(); e.OnJob = true; Assert.False(MedicMeal.WantsToEat(e));
            e = Hurt(); e.Fleeing = true; Assert.False(MedicMeal.WantsToEat(e));
            e = Hurt(); e.Recall = true; Assert.False(MedicMeal.WantsToEat(e));
            e = Hurt(); e.Captured = true; Assert.False(MedicMeal.WantsToEat(e));
            e = Hurt(); e.Dead = true; Assert.False(MedicMeal.WantsToEat(e));
            e = Hurt(); e.Grown = false; Assert.False(MedicMeal.WantsToEat(e));
            e = Hurt(); e.Place = MealPlace.Other; Assert.False(MedicMeal.WantsToEat(e));
            e = Hurt(); e.Place = MealPlace.Orbit; Assert.True(MedicMeal.WantsToEat(e));
        }

        [Fact] public void PickNearest_AndLogLines()
        {
            Assert.Equal(1, MedicMeal.PickNearest(new[] { 9f, 2f, 5f }));
            Assert.Equal(-1, MedicMeal.PickNearest(new float[0]));
            Assert.Equal("Medic Slime: Porter Slime bites, +3 health (7/12), Medic 8/12", MedicMeal.LogLine("Porter Slime", 3, 7, 12, 8, 12));
            Assert.Equal("Medic Slime: Porter Slime refused: Too small to bite (Medic 1/12)", MedicMeal.RefusalLine("Porter Slime", 1, 12));
        }
    }
}
