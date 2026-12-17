namespace Editalize.Modules.Identity.Application;

public sealed class EmailDeliveryException : Exception
{
    public EmailDeliveryException()
        : base("Não foi possível enviar o e-mail.")
    {
    }
}
