
namespace DonationHub.Domain.Common;

public sealed class DomainException : Exception
{
    public string Code { get; }
    public IReadOnlyList<object> Args { get; }  
    public DomainException(string code, string message, params object[] args) : base(message)
    {
        Code = code;
        Args = args;
    }
}