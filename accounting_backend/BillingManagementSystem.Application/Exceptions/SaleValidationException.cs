namespace BillingManagementSystem.Application.Exceptions;

public class SaleValidationException : Exception
{
    public SaleValidationException(string message) : base(message)
    {
    }

    public SaleValidationException(string message, Exception innerException) 
        : base(message, innerException)
    {
    }
}
