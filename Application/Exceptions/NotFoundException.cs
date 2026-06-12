
namespace Application.Exceptions
{
    public class NotFoundException : Exception
    {
        // نجبر المبرمج على تمرير اسم الجدول (الكيان) والـ ID
        public NotFoundException(string entityName, object id)
       : base($"لم يتم العثور على {entityName} بالمعرف ({id}).")
        {
        }

        public NotFoundException(string entityName, params object[] keys)
            : base($"لم يتم العثور على {entityName} باستخدام المفاتيح ({string.Join(", ", keys)}).")
        {
        }
    }
}