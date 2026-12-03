namespace BillingManagementSystem.Domain.Enums
{
    public enum TaxType
    {
        GST,      // CGST + SGST
        IGST,     // Inter-state GST
        VAT,      // Value Added Tax (single component, e.g. GCC countries)
        NonTax    // No tax
    }
}
