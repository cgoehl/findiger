namespace Findiger.Backend;

static class Extensions
{
	public static void DoForEach<T>(this IEnumerable<T> enumerable, Action<T> action)
	{
		foreach (var element in enumerable)
		{
			action(element);
		}
	}

	public static async Task DoForEach<T>(this IEnumerable<T> enumerable, Func<T, Task> action)
	{
		foreach (var element in enumerable)
		{
			await action(element);
		}
	}
}