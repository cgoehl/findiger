using System.Timers;

namespace Findiger.Backend;

class Clock : IClock
{
	public DateTimeOffset Now() => DateTimeOffset.Now;

	public IDisposable RunEvery(TimeSpan interval, Action action) 
	{
		void OnElapsed(object _, ElapsedEventArgs  e) {
			action();
		}

		// we ignore the runtime of the action for now...
		var timer = new System.Timers.Timer(interval);
		timer.Elapsed += OnElapsed;
		timer.Start();

		return new DelegateDispoable(() => {
			timer.Stop();
			timer.Dispose();
		});
	}
}
