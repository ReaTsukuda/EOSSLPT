namespace Shared;

public static class CoordToSector
{
  public static string X(S32 x)
  {
    return x switch
    {
      >= 0 and <= 4   => "1",
      >= 5 and <= 9   => "2",
      >= 10 and <= 14 => "3",
      >= 15 and <= 19 => "4",
      >= 20 and <= 24 => "5",
      >= 25 and <= 29 => "6",
      >= 30 and <= 34 => "7",
      _               => throw new ArgumentException("X was beyond what should be possible")
    };
  }
  
  public static string Y(S32 y)
  {
    return y switch
    {
      >= 0 and <= 4   => "A",
      >= 5 and <= 9   => "B",
      >= 10 and <= 14 => "C",
      >= 15 and <= 19 => "D",
      >= 20 and <= 24 => "E",
      >= 25 and <= 29 => "F",
      _               => throw new ArgumentException("YCoord was beyond what should be possible")
    };
  }
}