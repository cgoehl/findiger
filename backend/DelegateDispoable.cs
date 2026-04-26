namespace Findiger.Backend;

sealed class DelegateDispoable : IDisposable
{
	private readonly Action onDispose;

	public DelegateDispoable(Action onDispose) 
	{
		this.onDispose = onDispose;
	}

	public void Dispose()
	{
		this.onDispose();
	}
}