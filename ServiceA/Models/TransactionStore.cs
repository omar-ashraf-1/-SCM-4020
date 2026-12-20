
using ServiceA.Models;

namespace ServiceA.Models;

public static class TransactionStore
{
    public static List<Transaction> Transactions { get; } = new();

    public static readonly SemaphoreSlim Lock = new(1, 1);
}
