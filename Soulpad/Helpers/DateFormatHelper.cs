namespace Soulpad.Helpers;

public static class DateFormatHelper
{
    public static string Time(string format) =>
        format == "24h" ? "HH:mm" : "h:mm tt";

    public static string FullDate(string format) =>
        format == "24h" ? "dddd, MMMM d, yyyy HH:mm" : "dddd, MMMM d, yyyy h:mm tt";

    public static string ShortDateWithTime(string format) =>
        format == "24h" ? "MMM d - HH:mm" : "MMM d - h:mm tt";

    public static string DateTimeStamp(string format) =>
        format == "24h" ? "MMM d, yyyy HH:mm" : "MMM d, yyyy h:mm tt";
}
