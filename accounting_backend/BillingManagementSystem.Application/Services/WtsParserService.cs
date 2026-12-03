using BillingManagementSystem.Application.Dtos.A4Template;
using System.Xml.Linq;

namespace BillingManagementSystem.Application.Services
{
    public class WtsParserService
    {
        // Known item-table column element names in WTS <Data> section
        private static readonly HashSet<string> DataColumnKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "No", "Product", "ProductName", "unit", "MRP", "Price", "Qty", "FQty",
            "GrossAmt", "DiscPer", "DiscAmt", "Taxable", "GST", "GstAmt",
            "cgst", "cgstAmt", "sgst", "sgstAmt", "KFC", "Total", "stock",
            "RateIN", "ExtraCol", "RegionalName", "hsncode"
        };

        // Known header element names in WTS <Header> section
        private static readonly HashSet<string> HeaderKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "Company", "CompanyAddress", "TaxDelaration", "InvoiceName", "GSTIN",
            "VchNo", "VchDate", "VchTime", "PayMode", "Party", "PartyName",
            "PartyRegional", "PartyAddress", "PartyPhone", "PartyTin", "TaxMode",
            "HRemarks", "OrderDetail", "DespatchDetail", "Type",
            "Waiter", "Table", "Chair", "Pax", "Token", "KOTNo",
            "OrderNo", "OrderDate", "DelNoteNo", "DelNoteDate"
        };

        // Known footer element names in WTS <Footer> section
        private static readonly HashSet<string> FooterKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "TQty", "TGross", "TIDisc", "TTaxable", "TTax", "TTotal",
            "TQtyF", "TGrossF", "TIDiscF", "TTaxableF", "TTaxF", "TTotalF",
            "tgstAmt", "tcgstAmt", "tsgstAmt",
            "T5GST", "T12GST", "T18GST", "T28GST",
            "T5Taxable", "T12Taxable", "T18Taxable", "T28Taxable",
            "tcessAmt", "TKFC", "STax", "SCess", "Savings",
            "OtherExp", "FreightCoolie", "Remarks", "CashDisc", "RoundOFF",
            "RecAmt", "BalAmt", "Discount", "BillAmt", "TaxAmt",
            "BillAmtF", "TaxAmtF", "Inwords", "Loyalty",
            "PaidAmount", "CurrentBalance", "PreviousBalance",
            "MixCashAmt", "MixCardAmt", "MixCredAmt", "NetBalance", "SalePerson",
            "CDRecAmt", "CDBalAmt"
        };

        public WtsParseResultDto Parse(Stream fileStream, string fileName)
        {
            var doc = XDocument.Load(fileStream);
            var root = doc.Root ?? throw new InvalidOperationException("Invalid WTS file: no root element.");

            var result = new WtsParseResultDto { FileName = fileName };

            // Parse Settings
            var settings = root.Element("Settings");
            if (settings != null)
            {
                result.PageWidth = ParseDecimal(settings, "PaperWidth");
                result.PageHeight = ParseDecimal(settings, "PaperHeight");
                result.Landscape = ParseBool(settings, "Landscape");
            }

            // Parse Data (item columns)
            var data = root.Element("Data");
            if (data != null)
            {
                foreach (var el in data.Elements())
                {
                    var name = el.Name.LocalName;
                    if (!DataColumnKeys.Contains(name)) continue;

                    var isPrint = ParseBool(el, "Print");
                    if (isPrint)
                        result.VisibleColumns.Add(name);
                    else
                        result.HiddenColumns.Add(name);
                }
            }

            // Parse Header fields
            var header = root.Element("Header");
            if (header != null)
            {
                foreach (var el in header.Elements())
                {
                    var name = el.Name.LocalName;
                    if (!HeaderKeys.Contains(name)) continue;

                    result.HeaderFields[name] = ParseBool(el, "Print");
                }
            }

            // Parse Footer fields
            var footer = root.Element("Footer");
            if (footer != null)
            {
                foreach (var el in footer.Elements())
                {
                    var name = el.Name.LocalName;
                    if (FooterKeys.Contains(name))
                    {
                        result.FooterFields[name] = ParseBool(el, "Print");
                    }
                }
            }

            // Also check FText elements in Footer for bank/signature sections
            if (footer != null)
            {
                for (int i = 1; i <= 15; i++)
                {
                    var ftextEl = footer.Element($"FText{i}");
                    if (ftextEl != null)
                    {
                        var text = ftextEl.Element("Text")?.Value ?? "";
                        var isPrint = ParseBool(ftextEl, "Print");

                        if (text.Contains("Bank", StringComparison.OrdinalIgnoreCase))
                            result.FooterFields["BankDetails"] = isPrint;
                        else if (text.Contains("Signatory", StringComparison.OrdinalIgnoreCase)
                              || text.Contains("Signature", StringComparison.OrdinalIgnoreCase))
                            result.FooterFields["Signature"] = isPrint;
                        else if (text.Contains("Seal", StringComparison.OrdinalIgnoreCase))
                            result.FooterFields["CustomerSeal"] = isPrint;
                    }
                }
            }

            return result;
        }

        private static decimal ParseDecimal(XElement parent, string name)
        {
            var val = parent.Element(name)?.Value;
            return decimal.TryParse(val, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0;
        }

        private static bool ParseBool(XElement parent, string name)
        {
            var val = parent.Element(name)?.Value;
            return string.Equals(val, "True", StringComparison.OrdinalIgnoreCase);
        }
    }
}
