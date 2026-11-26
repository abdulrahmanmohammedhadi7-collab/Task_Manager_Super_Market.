namespace Application.Common.Models;

// يمثل لقطة الضريبة السريعة (النسبة والنوع)
public record TaxCacheItem(decimal RatePercentage, string CalculationType);