namespace API.Requests.TaxClasses
{
    public sealed record CreateTaxClassRequest(string ClassName, string CalculationType, decimal DefaultRate, string? Description);
}
