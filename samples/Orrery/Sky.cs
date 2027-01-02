namespace Orrery;

/// <summary>
/// Where the planets are: the approximate Keplerian elements of NASA JPL (E. M. Standish), good for the years 1800 to 2050.
/// </summary>
static class Sky
{
	public static readonly DateTime J2000 = new(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);

	// a (au), e, I, L, longitude of perihelion, of the node (degrees), then the change of e, L and the perihelion in a century.
	static readonly Dictionary<string, double[]> s_elements = new()
	{
		["Mercury"] = [0.38709927, 0.20563593, 7.00497902, 252.25032350, 77.45779628, 48.33076593, 0.00001906, 149472.67411175, 0.16047689],
		["Venus"] = [0.72333566, 0.00677672, 3.39467605, 181.97909950, 131.60246718, 76.67984255, -0.00004107, 58517.81538729, 0.00268329],
		["Earth"] = [1.00000261, 0.01671123, 0, 100.46457166, 102.93768193, 0, -0.00004392, 35999.37244981, 0.32327364],
		["Mars"] = [1.52371034, 0.09339410, 1.84969142, -4.55343205, -23.94362959, 49.55953891, 0.00007882, 19140.30268499, 0.44441088],
		["Jupiter"] = [5.20288700, 0.04838624, 1.30439695, 34.39644051, 14.72847983, 100.47390909, -0.00013253, 3034.74612775, 0.21252668],
		["Saturn"] = [9.53667594, 0.05386179, 2.48599187, 49.95424423, 92.59887831, 113.66242448, -0.00050991, 1222.49362201, -0.41897216],
		["Uranus"] = [19.18916464, 0.04725744, 0.77263783, 313.23810451, 170.95427630, 74.01692503, -0.00004397, 428.48202785, 0.40805281],
		["Neptune"] = [30.06992276, 0.00859048, 1.77004347, -55.12002969, 44.96476227, 131.78422574, 0.00005105, 218.45945325, -0.32241464],
	};

	/// <summary>The place of a planet around the sun, in astronomical units, in the plane of the earth's orbit and above it.</summary>
	public static (double X, double Y, double Z) Place(string planet, DateTime time)
	{
		if (!s_elements.TryGetValue(planet, out var k))
			return default;
		var t = (time - J2000).TotalDays / 36525;
		var e = k[1] + k[6] * t;
		var perihelion = k[4] + k[8] * t;
		var mean = Radians(Math.IEEERemainder(k[3] + k[7] * t - perihelion, 360));
		var anomaly = mean;
		for (var i = 0; i < 6; i++)
			anomaly -= (anomaly - e * Math.Sin(anomaly) - mean) / (1 - e * Math.Cos(anomaly));
		var x = k[0] * (Math.Cos(anomaly) - e);
		var y = k[0] * Math.Sqrt(1 - e * e) * Math.Sin(anomaly);
		var (sw, cw) = Math.SinCos(Radians(perihelion - k[5]));
		var (so, co) = Math.SinCos(Radians(k[5]));
		var (si, ci) = Math.SinCos(Radians(k[2]));
		return ((cw * co - sw * so * ci) * x + (-sw * co - cw * so * ci) * y,
			(cw * so + sw * co * ci) * x + (-sw * so + cw * co * ci) * y,
			sw * si * x + cw * si * y);
	}

	/// <summary>The direction of the moon from the earth, in radians.</summary>
	public static double Moon(DateTime time) => Radians(218.316 + 13.176396 * (time - J2000).TotalDays % 360);

	public static double Distance((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
		Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

	static double Radians(double degrees) => degrees * Math.PI / 180;
}
