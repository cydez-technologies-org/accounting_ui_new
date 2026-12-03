namespace BillingManagementSystem.Application.Exceptions;

public class PaymentValidationException : Exception
{
    public PaymentValidationException(string message) : base(message)
    {
    }

    public PaymentValidationException(string message, Exception innerException) 
        : base(message, innerException)
    {
    }
}
