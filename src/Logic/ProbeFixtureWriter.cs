using System.Collections.Generic;
using System.Threading.Tasks;

namespace GoodForBusiness.Logic
{
    /// <summary>One producer. Serialize debug snapshots in order, including retries for the same file.</summary>
    public sealed class ProbeFixtureWriter
    {
        private Task _last = Task.CompletedTask;

        private TaskCompletionSource<bool>? _plan;

        public void DeferUntilPlan()
        {
            Release();
            _plan = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _last = Task.WhenAll(_last, _plan.Task);
        }

        public void Release()
        {
            _plan?.TrySetResult(true);
            _plan = null;
        }

        public Task<double> Enqueue(ProbeFixtureData data, Dictionary<int, string[]> notes, string path)
        {
            var write = _last.ContinueWith(_ =>
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                var text = ProbeFixture.Write(data, (ix, iz) => notes.TryGetValue(ProbeGrid.CellIndex(data.Half, ix, iz), out var n) ? n : null);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                System.IO.File.WriteAllText(path, text);
                return timer.Elapsed.TotalMilliseconds;
            }, TaskScheduler.Default);
            _last = write;
            return write;
        }
    }
}
