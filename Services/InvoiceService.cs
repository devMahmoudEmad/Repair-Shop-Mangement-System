using System.Diagnostics;
using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using QuestPDF.Helpers;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;

namespace AbuEishaRepairShop.Desktop.Services;

public class InvoiceService
{
    private readonly DeviceService _deviceService;
    private readonly UserService _userService;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly InvoiceNumberService _invoiceNumberService;

    public InvoiceService(DeviceService deviceService, UserService userService, IInvoiceRepository invoiceRepository, InvoiceNumberService invoiceNumberService)
    {
        _deviceService = deviceService;
        _userService = userService;
        _invoiceRepository = invoiceRepository;
        _invoiceNumberService = invoiceNumberService;
    }

    public async Task<string?> GenerateAndOpenAsync(int deviceId)
    {
        var device = await _deviceService.GetDeviceByIdAsync(deviceId);
        if (device == null) return null;

        // Create invoice record with unique immutable InvoiceId
        var total = device.Cost; // assumes cost is final total
        var invoiceId = await _invoiceNumberService.CreateInvoiceAsync(device.Id, null, total);

        var model = BuildModel(device, invoiceId);
        var filePath = EnsurePath(invoiceId);
        var doc = new InvoiceDocument(model);
        doc.GeneratePdf(filePath);
        TryOpen(filePath);
        return filePath;
    }

    public async Task<string?> GenerateAndOpenAsync(int deviceId, long existingInvoiceId)
    {
        var device = await _deviceService.GetDeviceByIdAsync(deviceId);
        if (device == null) return null;
        var model = BuildModel(device, existingInvoiceId);
        var filePath = EnsurePath(existingInvoiceId);
        var doc = new InvoiceDocument(model);
        doc.GeneratePdf(filePath);
        TryOpen(filePath);
        return filePath;
    }

    private InvoiceModel BuildModel(Device device, long invoiceId)
    {
        var currentUser = _userService.CurrentUser;
        var model = new InvoiceModel
        {
            InvoiceId = invoiceId,
            DeviceNumber = device.TicketNumber,
            IssueDate = DateTime.Now,
            CashierName = currentUser?.FullName ?? "المستخدم",
            CustomerName = device.CustomerName,
            CustomerPhone = device.CustomerPhone,
            DeviceType = device.DeviceType,
            ProblemDescription = device.ReportedIssue,
            FinalNotes = device.FinalNotes,
            Paid = device.PaidAmount,
            Discount = 0,
            LogoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "img", "logo2.png")
        };

        model.Items.Add(new InvoiceItem
        {
            Description = string.IsNullOrWhiteSpace(device.ReportedIssue) ? "خدمة إصلاح" : $"خدمة إصلاح - {device.ReportedIssue}",
            Quantity = 1,
            UnitPrice = device.Cost
        });

        return model;
    }

    private static string EnsurePath(long invoiceId)
    {
        var dir = System.IO.Path.Combine(AppContext.BaseDirectory, "Invoices");
        Directory.CreateDirectory(dir);
        var name = $"Invoice_{invoiceId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
        return System.IO.Path.Combine(dir, name);
    }

    private static void TryOpen(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch { }
    }
}

internal class InvoiceDocument : IDocument
{
    private readonly InvoiceModel _m;
    public InvoiceDocument(InvoiceModel m) => _m = m;

    public DocumentMetadata GetMetadata() => DocumentMetadata.Default;
    public DocumentSettings GetSettings() => new DocumentSettings { ImageCompressionQuality = ImageCompressionQuality.Medium };

    public void Compose(IDocumentContainer container)
    {
        // Thermal receipt 58mm (~220pt width), unlimited height
        container.Page(p =>
        {
            // 58mm thermal roll: fixed width with continuous height to match content
            p.ContinuousSize(220);
            p.Margin(4);
            p.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(10));
            p.Content().PaddingHorizontal(0).Column(c =>
            {
                Header(c);
                Body(c);
                Totals(c);
                Footer(c);
            });
        });
    }
    void Header(ColumnDescriptor c)
    {
        c.Item().AlignCenter().Text(_m.ShopName).Bold().FontSize(12);
        // Contact lines below (no email)
        c.Item().AlignCenter().Text("phone: 01029496589").FontSize(9);
        c.Item().AlignCenter().Text("WhatsApp: 01280133006").FontSize(9);
        c.Item().LineHorizontal(0.5f);
    }

    void Body(ColumnDescriptor c)
    {
        c.Item().Row(r =>
        {
            r.RelativeItem().AlignRight().Text($"فاتورة رقم: {_m.InvoiceId}").FontSize(9);
        });
        c.Item().Row(r =>
        {
            r.RelativeItem().AlignRight().Text($"رقم التذكرة: {_m.DeviceNumber}").FontSize(9);
        });
        c.Item().Row(r =>
        {
            r.RelativeItem().AlignRight().Text($"العميل: {_m.CustomerName}").FontSize(9);
        });
        c.Item().Row(r =>
        {
            r.RelativeItem().AlignRight().Text($"التاريخ: {_m.IssueDate:yyyy/MM/dd HH:mm}").FontSize(9);
        });
        c.Item().LineHorizontal(0.5f);

        // Items list: name left, price right
        foreach (var it in _m.Items)
        {
            c.Item().Row(r =>
            {
                r.RelativeItem().AlignLeft().Text(it.Description).FontSize(9);
                r.ConstantItem(60).AlignRight().Text(F(it.Total)).FontSize(9);
            });
        }
        c.Item().LineHorizontal(0.5f);
    }

    void Totals(ColumnDescriptor c)
    {
        c.Item().Row(r =>
        {
            r.RelativeItem().AlignRight().Text("الإجمالي:").Bold().FontSize(10);
            r.ConstantItem(60).AlignRight().Text(F(_m.Total)).Bold().FontSize(10);
        });
    }

    void Footer(ColumnDescriptor c)
    {
        c.Item().LineHorizontal(0.5f);
        c.Item().AlignCenter().Text("شكراً لزيارتكم").FontSize(10);
        c.Item().AlignCenter().Text("الضمان 3 شهور من الاستلام").FontSize(9);
        c.Item().AlignCenter().Text("عند الاستخدام الطبيعى").FontSize(8);
    }

    static string F(decimal v) => v.ToString("F2", CultureInfo.InvariantCulture);
}
