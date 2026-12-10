public static class BattleScoreRule
{

    public static string FormatScore(int score)
    {
        long value = score < 0 ? 0L : score;
        if (value < 10000L)
        {
            return value.ToString();
        }

        long yi = value / 100000000L;
        long wan = (value % 100000000L) / 10000L;
        long remainder = value % 10000L;
        string result = string.Empty;

        if (yi > 0L)
        {
            result += yi + "亿";
        }

        if (wan > 0L)
        {
            result += wan + "万";
        }

        if (remainder > 0L)
        {
            result += remainder.ToString("D4");
        }

        return result;
    }
}
