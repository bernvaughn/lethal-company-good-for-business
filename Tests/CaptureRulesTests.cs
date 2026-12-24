using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CaptureRulesTests
    {
        private const string Id = "com.example.spiders";

        private static CaptureVerdict Capture(bool host = true, bool slime = true, bool dead = false, bool busy = false,
            bool tooBig = false, string? current = "", string? id = Id)
            => CaptureRules.CheckCapture(host, slime, dead, busy, tooBig, current, id);

        [Fact] public void Ok_on_a_free_slime() => Assert.Equal(CaptureVerdict.Ok, Capture());
        [Fact] public void Client_is_refused() => Assert.Equal(CaptureVerdict.NotHost, Capture(host: false));
        [Fact] public void Non_slime_is_refused() => Assert.Equal(CaptureVerdict.NotSlime, Capture(slime: false));
        [Fact] public void Dead_is_refused() => Assert.Equal(CaptureVerdict.Dead, Capture(dead: true));
        [Fact] public void Busy_is_refused() => Assert.Equal(CaptureVerdict.Busy, Capture(busy: true));
        [Fact] public void Too_big_is_refused() => Assert.Equal(CaptureVerdict.TooBig, Capture(tooBig: true));

        [Fact]
        public void Double_capture_is_refused_even_by_the_same_captor()
        {
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Capture(current: "other.mod"));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Capture(current: Id));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Null_empty_and_blank_ids_are_refused(string? id) =>
            Assert.Equal(CaptureVerdict.BadCaptorId, Capture(id: id));

        [Fact]
        public void Long_id_is_refused()
        {
            Assert.Equal(CaptureVerdict.BadCaptorId, Capture(id: new string('a', CaptureRules.MaxCaptorIdLength + 1)));
            Assert.Equal(CaptureVerdict.Ok, Capture(id: new string('a', CaptureRules.MaxCaptorIdLength)));
        }

        [Fact] public void Same_id_releases() => Assert.Equal(CaptureVerdict.Ok, CaptureRules.CheckRelease(true, Id, Id));
        [Fact] public void Wrong_id_cannot_release() => Assert.Equal(CaptureVerdict.WrongCaptor, CaptureRules.CheckRelease(true, Id, "other.mod"));
        [Fact] public void Id_compare_is_case_sensitive() => Assert.Equal(CaptureVerdict.WrongCaptor, CaptureRules.CheckRelease(true, Id, Id.ToUpperInvariant()));
        [Fact] public void Release_on_a_client_is_refused() => Assert.Equal(CaptureVerdict.NotHost, CaptureRules.CheckRelease(false, Id, Id));
        [Fact] public void Release_of_a_free_slime_is_refused() => Assert.Equal(CaptureVerdict.NotCaptured, CaptureRules.CheckRelease(true, "", Id));
        [Fact] public void Release_with_null_id_is_refused() => Assert.Equal(CaptureVerdict.WrongCaptor, CaptureRules.CheckRelease(true, Id, null));
    }
}
