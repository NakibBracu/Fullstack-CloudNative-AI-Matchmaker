using API.Entities;
using API.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace API.Services
{
    public class QuestPdfVoucherService : IVoucherGeneratorService
    {
        public Stream GenerateVoucherStream(AppUser user, PaymentTransaction transaction)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(2.5f, Unit.Centimetre); // Slightly larger margin for a cleaner look
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10).FontFamily(Fonts.Lato).FontColor(Colors.Grey.Darken3));

                    page.Header().Element(c => ComposeHeader(c, transaction));
                    page.Content().Element(c => ComposeContent(c, user, transaction));
                    page.Footer().Element(ComposeFooter);
                });
            });

            var stream = new MemoryStream();
            document.GeneratePdf(stream);
            stream.Position = 0;

            return stream;
        }

        private void ComposeHeader(IContainer container, PaymentTransaction transaction)
        {
            container.PaddingBottom(20).BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Row(row =>
            {
                // Left side: Branding and Company Info
                row.RelativeItem().Column(column =>
                {
                    column.Item().Text("MatchMaking").FontSize(28).Black().FontColor(Colors.Indigo.Darken2);
                    column.Item().Text("OFFICIAL RECEIPT").FontSize(10).SemiBold().FontColor(Colors.Indigo.Lighten1);

                    column.Item().PaddingTop(10).Text("MatchMaking Inc.").SemiBold();
                    column.Item().Text("123 Tech Avenue, Dhaka, 1212");
                    column.Item().Text("VAT/BIN: 000000000-0000");
                });

                // Right side: Status Badge
                var isSuccess = transaction.Status.Equals("SUCCESS", StringComparison.OrdinalIgnoreCase);
                var statusColor = isSuccess ? Colors.Green.Darken2 : Colors.Red.Darken2;
                var statusBg = isSuccess ? Colors.Green.Lighten4 : Colors.Red.Lighten4;

                row.ConstantItem(140).AlignRight().Column(col =>
                {
                    col.Item().Background(statusBg).PaddingVertical(6).PaddingHorizontal(12).AlignCenter()
                        .Text(transaction.Status.ToUpper())
                        .FontColor(statusColor).ExtraBold().FontSize(12);
                });
            });
        }

        private void ComposeContent(IContainer container, AppUser user, PaymentTransaction transaction)
        {
            container.PaddingVertical(20).Column(column =>
            {
                column.Spacing(25);

                // 2-Column Grid for Customer and Transaction Details
                column.Item().Row(row =>
                {
                    // Customer Details
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("BILLED TO").FontSize(9).SemiBold().FontColor(Colors.Grey.Medium);
                        col.Item().PaddingBottom(2).LineHorizontal(1).LineColor(Colors.Grey.Lighten3);

                        col.Item().PaddingTop(5).Text(user.DisplayName ?? user.Email).SemiBold().FontSize(12).FontColor(Colors.Black);
                        col.Item().Text(user.Email);
                    });

                    row.ConstantItem(20); // Spacing between columns

                    // Receipt Details
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("RECEIPT DETAILS").FontSize(9).SemiBold().FontColor(Colors.Grey.Medium);
                        col.Item().PaddingBottom(2).LineHorizontal(1).LineColor(Colors.Grey.Lighten3);

                        col.Item().PaddingTop(5).Grid(grid =>
                        {
                            grid.Columns(2);
                            grid.Spacing(5);

                            grid.Item().Text("Receipt No:");
                            grid.Item().AlignRight().Text(transaction.TranId).SemiBold().FontColor(Colors.Black);

                            var dateToShow = transaction.PaidAt ?? transaction.CreatedAt;
                            grid.Item().Text("Date Paid:");
                            grid.Item().AlignRight().Text($"{dateToShow:MMM dd, yyyy}").SemiBold().FontColor(Colors.Black);

                            if (!string.IsNullOrWhiteSpace(transaction.BankTranId))
                            {
                                grid.Item().Text("Bank Ref:");
                                grid.Item().AlignRight().Text(transaction.BankTranId).SemiBold().FontColor(Colors.Black);
                            }
                        });
                    });
                });

                // Line Item Details
                column.Item().PaddingTop(10).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3); // Description
                        columns.RelativeColumn(1); // Payment Method
                        columns.RelativeColumn(1); // Amount
                    });

                    // Table Header
                    table.Header(header =>
                    {
                        header.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(5).Text("DESCRIPTION").FontSize(9).SemiBold().FontColor(Colors.Grey.Medium);
                        header.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(5).AlignCenter().Text("METHOD").FontSize(9).SemiBold().FontColor(Colors.Grey.Medium);
                        header.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(5).AlignRight().Text("AMOUNT").FontSize(9).SemiBold().FontColor(Colors.Grey.Medium);
                    });

                    // Table Row
                    table.Cell().PaddingTop(10).Text($"Subscription: {transaction.SubscriptionTier.Replace("_", " ")}").FontSize(11).SemiBold().FontColor(Colors.Black);
                    table.Cell().PaddingTop(10).AlignCenter().Text(transaction.CardType ?? "Online").FontSize(11);
                    table.Cell().PaddingTop(10).AlignRight().Text($"{transaction.Currency} {transaction.Amount:N2}").FontSize(11).SemiBold().FontColor(Colors.Black);
                });

                // Total Summary Box
                column.Item().PaddingTop(10).Row(row =>
                {
                    row.RelativeItem(); // Empty space to push total to the right

                    row.ConstantItem(250).Background(Colors.Grey.Lighten4).Padding(15).Column(col =>
                    {
                        col.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Total Amount").FontSize(14).SemiBold();
                            r.RelativeItem().AlignRight().Text($"{transaction.Currency} {transaction.Amount:N2}").FontSize(14).Bold().FontColor(Colors.Indigo.Darken2);
                        });
                    });
                });

                // Thank you note
                column.Item().PaddingTop(20).Text("Thank you for choosing MatchMaking. Your subscription is active and ready to use.")
                    .FontSize(10).Italic().FontColor(Colors.Grey.Medium);
            });
        }

        private void ComposeFooter(IContainer container)
        {
            container.BorderTop(1).BorderColor(Colors.Grey.Lighten2).PaddingTop(10).Row(row =>
            {
                row.RelativeItem().Text("Generated securely by MatchMaking").FontSize(8).FontColor(Colors.Grey.Medium);
                row.RelativeItem().AlignRight().Text("support@matchmaking.com | www.matchmaking.com").FontSize(8).FontColor(Colors.Grey.Medium);
            });
        }
    }
}
