using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class Payment
{
    public long PaymentId { get; set; }

    public string PaymentCode { get; set; } = null!;

    public long BookingId { get; set; }

    public string PaymentType { get; set; } = null!;

    public string PaymentMethod { get; set; } = null!;

    public decimal Amount { get; set; }

    public string Status { get; set; } = null!;

    public string? TransactionReference { get; set; }

    public string? ProofImageUrl { get; set; }

    public long? RelatedPaymentId { get; set; }

    public string? RecipientBankName { get; set; }

    public string? RecipientAccountNumber { get; set; }

    public string? RecipientAccountName { get; set; }

    public DateTime? OccurredAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public int? ConfirmedBy { get; set; }

    public DateTime? ConfirmedAt { get; set; }

    public string? Note { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual Booking Booking { get; set; } = null!;

    public virtual User? ConfirmedByNavigation { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual ICollection<Payment> InversePaymentNavigation { get; set; } = new List<Payment>();

    public virtual Payment? PaymentNavigation { get; set; }
}
