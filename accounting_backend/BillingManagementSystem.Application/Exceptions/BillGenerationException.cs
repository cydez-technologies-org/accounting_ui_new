namespace BillingManagementSystem.Application.Exceptions;

public class BillGenerationException : Exception
{
    public BillGenerationException(string message) : base(message)
    {
    }

    public BillGenerationException(string message, Exception innerException) 
        : base(message, innerException)
    {
    }
}
