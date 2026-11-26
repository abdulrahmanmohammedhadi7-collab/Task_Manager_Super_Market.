using Application.Interfaces.Services;
using Microsoft.Extensions.Configuration;


namespace Inferastructure.Services
{
    public class DateTimeProvider : IDateTimeProvider
    {
        private readonly double _utcOffsetHours;

        public DateTimeProvider(IConfiguration configuration)
        {
            // يقرأ فارق التوقيت من appsettings.json، وإذا لم يُكتب يعتمد توقيت اليمن (+3) افتراضياً
            _utcOffsetHours = configuration.GetValue<double?>("TimeSettings:UtcOffsetHours") ?? 3.0;
        }

        public DateTime UtcNow => DateTime.UtcNow;

        public DateTime Now => DateTime.SpecifyKind(
            DateTime.UtcNow.AddHours(_utcOffsetHours),
            DateTimeKind.Unspecified);

        public DateTime Today => Now.Date;
    }
}
