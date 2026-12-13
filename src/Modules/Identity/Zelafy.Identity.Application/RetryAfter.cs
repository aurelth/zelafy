namespace Zelafy.Identity.Application;

internal static class RetryAfter
{
    /// <summary>Segundos inteiros para esperar, sempre para cima: esperar menos que isso ainda seria cedo.</summary>
    public static int Seconds(TimeSpan wait) => (int)Math.Ceiling(Math.Max(0, wait.TotalSeconds));
}
