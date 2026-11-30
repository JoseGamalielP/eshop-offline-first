using System.Globalization;
using System.Text;
using Orders.API.Domain;

namespace Orders.API.Application;

public sealed class OrderPdfService
{
    public byte[] Generate(Order order)
    {
        return BuildPdf(order);
    }

    private static string Money(decimal value) => value.ToString("C", CultureInfo.GetCultureInfo("en-US"));

    private static byte[] BuildPdf(Order order)
    {
        var customerName = string.IsNullOrWhiteSpace(order.CustomerName) ? order.CustomerId : order.CustomerName;
        var content = new StringBuilder();
        content.AppendLine("q");
        content.AppendLine("0.95 0.98 1 rg");
        content.AppendLine("0 720 612 72 re f");
        content.AppendLine("0.12 0.20 0.34 rg");
        content.AppendLine("0 0 612 720 re f");
        content.AppendLine("0.98 0.99 1 rg");
        content.AppendLine("36 42 540 700 re f");
        content.AppendLine("Q");

        AddText(content, "Comprobante de compra", 56, 704, 22);
        AddText(content, "eShop Orders", 456, 710, 12);
        AddText(content, $"Orden: {Short(order.Id)}", 56, 666, 11);
        AddText(content, $"Cliente: {customerName}", 56, 646, 11);
        AddText(content, $"Fecha: {order.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC", 56, 626, 11);
        AddText(content, $"Estado: {order.Status}", 56, 606, 11);

        AddText(content, "Producto", 56, 560, 11);
        AddText(content, "Cant.", 330, 560, 11);
        AddText(content, "P. unitario", 390, 560, 11);
        AddText(content, "Total", 500, 560, 11);

        content.AppendLine("q");
        content.AppendLine("0.82 0.87 0.94 RG");
        content.AppendLine("56 550 500 0 l S");
        content.AppendLine("Q");

        var y = 526;
        foreach (var item in order.Items)
        {
            AddText(content, Trim(item.ProductName, 42), 56, y, 10);
            AddText(content, item.Quantity.ToString(CultureInfo.InvariantCulture), 338, y, 10);
            AddText(content, Money(item.UnitPrice), 390, y, 10);
            AddText(content, Money(item.LineTotal), 500, y, 10);
            y -= 22;
        }

        var totalsY = Math.Max(y - 16, 170);
        AddText(content, $"Subtotal: {Money(order.Subtotal)}", 390, totalsY, 11);
        AddText(content, $"Impuestos: {Money(order.Tax)}", 390, totalsY - 22, 11);

        content.AppendLine("q");
        content.AppendLine("0.91 0.95 1 rg");
        content.AppendLine($"360 {totalsY - 68} 196 38 re f");
        content.AppendLine("Q");
        AddText(content, $"TOTAL: {Money(order.Total)}", 390, totalsY - 55, 15);

        AddText(content, "Documento generado por eShop Orders", 56, 76, 9);
        AddText(content, "Este comprobante fue generado desde la orden persistida en Orders.API.", 56, 60, 8);
        var stream = content.ToString();

        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>\nendobj\n",
            "4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n",
            $"5 0 obj\n<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}endstream\nendobj\n"
        };

        var pdf = new StringBuilder();
        pdf.AppendLine("%PDF-1.4");
        var offsets = new List<int> { 0 };

        foreach (var obj in objects)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString()));
            pdf.Append(obj);
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.AppendLine("xref");
        pdf.AppendLine($"0 {objects.Count + 1}");
        pdf.AppendLine("0000000000 65535 f ");
        foreach (var offset in offsets.Skip(1))
            pdf.AppendLine($"{offset:0000000000} 00000 n ");

        pdf.AppendLine("trailer");
        pdf.AppendLine($"<< /Size {objects.Count + 1} /Root 1 0 R >>");
        pdf.AppendLine("startxref");
        pdf.AppendLine(xrefOffset.ToString(CultureInfo.InvariantCulture));
        pdf.AppendLine("%%EOF");

        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    private static void AddText(StringBuilder content, string text, int x, int y, int size)
    {
        content.AppendLine("BT");
        content.AppendLine($"/F1 {size} Tf");
        content.AppendLine($"{x} {y} Td");
        content.AppendLine($"({EscapePdfText(text)}) Tj");
        content.AppendLine("ET");
    }

    private static string Short(string id) => id.Length <= 18 ? id : $"{id[..18]}...";

    private static string Trim(string value, int maxLength) =>
        value.Length <= maxLength ? value : $"{value[..Math.Max(maxLength - 3, 0)]}...";

    private static string EscapePdfText(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("(", "\\(", StringComparison.Ordinal)
            .Replace(")", "\\)", StringComparison.Ordinal);
}
