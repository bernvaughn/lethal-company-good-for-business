using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SafeInvokeTests
    {
        [Fact]
        public void Null_event_is_safe()
        {
            Action<int>? none = null;
            SafeInvoke.Raise(none, 1, null);
        }

        [Fact]
        public void Throwing_listener_does_not_stop_the_others()
        {
            var calls = new List<string>();
            var errors = new List<Exception>();
            Action<int, string> ev = null!;
            ev += (a, b) => calls.Add("first");
            ev += (a, b) => throw new InvalidOperationException("boom");
            ev += (a, b) => calls.Add("third");
            SafeInvoke.Raise(ev, 1, "x", errors.Add);
            Assert.Equal(new[] { "first", "third" }, calls);
            Assert.Single(errors);
        }

        [Fact]
        public void All_arities_pass_their_arguments()
        {
            int sum = 0;
            SafeInvoke.Raise<int>(a => sum += a, 1, null);
            SafeInvoke.Raise<int, int>((a, b) => sum += a + b, 2, 3, null);
            SafeInvoke.Raise<int, int, int>((a, b, c) => sum += a + b + c, 4, 5, 6, null);
            Assert.Equal(1 + 5 + 15, sum);
        }

        [Fact]
        public void Throwing_logger_is_safe()
        {
            Action<int> ev = _ => throw new Exception("a");
            SafeInvoke.Raise(ev, 1, _ => throw new Exception("log"));
        }

        [Fact]
        public void TestList_ignores_null_and_duplicates_and_removes()
        {
            var list = new TestList<int>();
            Func<int, bool> t = x => x > 1;
            Assert.False(list.Add(null));
            Assert.True(list.Add(t));
            Assert.False(list.Add(t));
            Assert.Equal(1, list.Count);
            Assert.False(list.Remove(null));
            Assert.True(list.Remove(t));
            Assert.False(list.Remove(t));
            Assert.Equal(0, list.Count);
        }

        [Fact]
        public void TestList_throwing_test_counts_as_false_and_is_logged()
        {
            var list = new TestList<int>();
            var errors = new List<Exception>();
            list.Add(_ => throw new InvalidOperationException());
            Assert.False(list.AnyTrue(1, errors.Add));
            Assert.Single(errors);
            list.Add(x => x == 1);
            Assert.True(list.AnyTrue(1, errors.Add));
            Assert.False(list.AnyTrue(2, null));
        }

        [Fact]
        public void Empty_TestList_is_false() => Assert.False(new TestList<int>().AnyTrue(1, null));
    }
}
