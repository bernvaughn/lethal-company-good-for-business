using System;
using GoodForBusiness.Core;
using Xunit;
using Api = GoodForBusiness.GoodForBusinessAPI;
using LogicEmotion = GoodForBusiness.Logic.SlimeEmotion;

namespace GoodForBusiness.Tests
{
    public class ApiTypesTests
    {
        [Fact] public void Api_version_is_three() => Assert.Equal(3, Api.ApiVersion);

        [Fact]
        public void Api_version_is_a_property_not_a_const()
        {
            var prop = typeof(Api).GetProperty("ApiVersion");
            Assert.NotNull(prop);
            Assert.Null(typeof(Api).GetField("ApiVersion"));
        }

        [Fact]
        public void Kind_numbers_are_pinned()
        {
            Assert.Equal(0, (int)Api.SlimeKind.None);
            Assert.Equal(1, (int)Api.SlimeKind.Equipment);
            Assert.Equal(2, (int)Api.SlimeKind.BeeLover);
            Assert.Equal(3, (int)Api.SlimeKind.Medic);
            Assert.Equal(4, (int)Api.SlimeKind.Lantern);
            Assert.Equal(5, (int)Api.SlimeKind.Scout);
            Assert.Equal(9, (int)Api.SlimeKind.Rescue);
            Assert.Equal(Api.SlimeKind.Rescue, Api.ToApi(SlimeType.Rescue));
            Assert.Equal(10, (int)Api.SlimeKind.Porter);
            Assert.Equal(Api.SlimeKind.Porter, Api.ToApi(SlimeType.Porter));
            Assert.Equal(11, (int)Api.SlimeKind.Scavenger);
            Assert.Equal(Api.SlimeKind.Scavenger, Api.ToApi(SlimeType.Scavenger));
            Assert.Equal(12, (int)Api.SlimeKind.Casino);
            Assert.Equal(Api.SlimeKind.Casino, Api.ToApi(SlimeType.Casino));
            Assert.Equal(13, (int)Api.SlimeKind.Distraction);
            Assert.Equal(Api.SlimeKind.Distraction, Api.ToApi(SlimeType.Distraction));
            Assert.Equal(14, (int)Api.SlimeKind.Cooking);
            Assert.Equal(Api.SlimeKind.Cooking, Api.ToApi(SlimeType.Cooking));
            Assert.Equal(15, (int)Api.SlimeKind.Forager);
            Assert.Equal(Api.SlimeKind.Forager, Api.ToApi(SlimeType.Forager));
        }

        [Fact]
        public void Emotion_numbers_are_pinned()
        {
            Assert.Equal(0, (int)Api.SlimeEmotion.Happy);
            Assert.Equal(1, (int)Api.SlimeEmotion.Excited);
            Assert.Equal(2, (int)Api.SlimeEmotion.Sad);
            Assert.Equal(3, (int)Api.SlimeEmotion.Scared);
            Assert.Equal(6, (int)Api.SlimeEmotion.Watching);
            Assert.Equal(Api.SlimeEmotion.Watching, Api.ToApi(GoodForBusiness.Logic.SlimeEmotion.Watching));
            Assert.Equal(GoodForBusiness.Logic.SlimeEmotion.Watching, Api.FromApi(Api.SlimeEmotion.Watching));
            Assert.Equal(4, (int)Api.SlimeEmotion.Hurt);
        }

        [Fact]
        public void Dance_reasons_keep_their_numbers()
        {
            Assert.False(Enum.IsDefined(typeof(Api.DanceReason), 1));
            Assert.False(Enum.IsDefined(typeof(GoodForBusiness.Logic.DanceReason), 1));
            Assert.Equal(2, (int)Api.DanceReason.MedicBite);
            Assert.Equal(9, (int)Api.DanceReason.CasinoJackpot);
            Assert.Equal(10, (int)Api.DanceReason.AteFromMedic);
        }

        [Fact]
        public void Every_slime_type_maps_by_name()
        {
            foreach (SlimeType t in Enum.GetValues(typeof(SlimeType)))
                Assert.Equal(t.ToString(), Api.ToApi(t).ToString());
        }

        [Fact]
        public void Unknown_slime_type_maps_to_none() => Assert.Equal(Api.SlimeKind.None, Api.ToApi((SlimeType)99));

        [Fact]
        public void Every_emotion_round_trips()
        {
            foreach (LogicEmotion e in Enum.GetValues(typeof(LogicEmotion)))
            {
                if (e == LogicEmotion.Dead || e == LogicEmotion.Asleep || e == LogicEmotion.Yawn) { Assert.Equal(Api.SlimeEmotion.Happy, Api.ToApi(e)); continue; } // internal only
                Assert.Equal(e.ToString(), Api.ToApi(e).ToString());
                Assert.Equal(e, Api.FromApi(Api.ToApi(e)));
            }
        }

        [Fact]
        public void Unknown_emotions_map_to_happy()
        {
            Assert.Equal(Api.SlimeEmotion.Happy, Api.ToApi((LogicEmotion)99));
            Assert.Equal(LogicEmotion.Happy, Api.FromApi((Api.SlimeEmotion)99));
        }
    }
}
