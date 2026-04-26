namespace Findiger.Backend;

interface IClock
{
	DateTimeOffset Now();
	public IDisposable RunEvery(TimeSpan interval, Action action);
}
