namespace API.Requests.TaxClasses
{
    public sealed record UpdateTaxClassRequest(string ClassName, decimal NewRate, string? Description);
}
