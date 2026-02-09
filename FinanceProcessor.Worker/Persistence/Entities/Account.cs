using System.ComponentModel.DataAnnotations;

namespace FinanceProcessor.Worker.Persistence.Entities;

public class Account
{
    public Guid AccountId { get; set; }
    public decimal Balance { get; set; }
    [Timestamp]
    public uint RowVersion { get; set; }

}
