using System.Text;
using EveryInvoice.Ksef;

namespace EveryInvoice.Countries.Tests;

/// <summary>FA(3) invoices made by this project, so no sample file has to be stored here.</summary>
internal static class Fa3Samples
{
    /// <summary>A small ordinary invoice.</summary>
    public static Fa3Invoice Simple()
    {
        var invoice = new Fa3Invoice
        {
            CreatedAt = new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero),
            Number = "FV/2026/03/17",
            IssueDate = new DateTime(2026, 3, 2),
            Total = 123m,
            Seller = new Fa3Party { Nip = "5260250274", Name = "Sprzedawca sp. z o.o.", Address = new Fa3Address { Country = "PL", Line1 = "ul. Prosta 1", Line2 = "00-950 Warszawa" } },
            Buyer = new Fa3Party { Nip = "1111111111", Name = "Nabywca S.A.", Address = new Fa3Address { Country = "PL", Line1 = "ul. Długa 7", Line2 = "31-147 Kraków" } },
        };
        invoice.VatTotals.Add(new Fa3VatTotal { Group = Fa3VatGroup.Standard, Net = 100m, Tax = 23m });
        invoice.Lines.Add(new Fa3Line { Number = 1, Name = "Usługa", Unit = "szt.", Quantity = 1, NetPrice = 100m, NetAmount = 100m, VatRate = "23" });
        return invoice;
    }

    public static byte[] Bytes(this Fa3Invoice invoice)
    {
        using var stream = new MemoryStream();
        invoice.Save(stream);
        return stream.ToArray();
    }

    public static string Text(this Fa3Invoice invoice) => Encoding.UTF8.GetString(invoice.Bytes());
}
