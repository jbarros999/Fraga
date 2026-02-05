namespace FinanceProcessor.Worker.Persistence.Entities;

public class Account
{
    public Guid AccountId { get; set; }

    public decimal Balance { get; set; }

    public byte[] RowVersion { get; set; } = default!;
}
