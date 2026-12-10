namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

internal static class ClockHold
{
    extension(AdjustableTimeProvider clock)
    {
        /// <summary>
        /// Runs <paramref name="command"/> until it first reads the clock, which commands do after loading and before
        /// saving; runs <paramref name="meanwhile"/> to completion; then lets the command finish. Unlike
        /// <see cref="AdjustableTimeProvider.ReadBarrier"/>, this fixes which of two commands commits first.
        /// </summary>
        public async Task<T> HoldAtFirstReadAsync<T>(Func<Task<T>> command, Func<Task> meanwhile)
        {
            using var hold = new Barrier(2);
            clock.FirstReadBarrier = hold;
            var running = Task.Run(command);
            var held = SpinWait.SpinUntil(() => hold.ParticipantsRemaining == 1 || running.IsCompleted, TimeSpan.FromSeconds(10));
            clock.FirstReadBarrier = null;
            if (!held || running.IsCompleted)
            {
                throw new InvalidOperationException("The command finished or timed out without reading the clock.");
            }

            await meanwhile();
            hold.SignalAndWait();
            return await running;
        }
    }
}
