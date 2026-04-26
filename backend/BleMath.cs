namespace Findiger.Backend.Tracking;

class BleMath
{
	// https://stackoverflow.com/a/61986152

	static double N = 2;

	//todo
	static double PL0 = 0;

	public double RssiFromDistance(double distance, double initialRssi)
	{
		return -10 * N * Math.Log10(distance) + initialRssi;
	}

	public double DistanceFromRssi(double rssi, double txPower)
	{
		return Math.Pow(10, ((double)(txPower - rssi - PL0)) / (10 * N));
	}
}