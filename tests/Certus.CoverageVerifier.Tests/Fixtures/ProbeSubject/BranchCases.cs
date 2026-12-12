namespace Certus.CoverageVerifier.Tests.Fixtures;

public static class BranchCases
{
    public static int Choose(bool take) => take ? 17 : 23;

    public static int Select(int index)
    {
        switch (index)
        {
            case 0:
            case 1:
                return 10;
            case 2:
                return 20;
            case 3:
                return 30;
            case 4:
                return 40;
            default:
                return -1;
        }
    }

    public static async Task<int> ChooseAsync(bool take)
    {
        await Task.Yield();
        return take ? 29 : 31;
    }
}
