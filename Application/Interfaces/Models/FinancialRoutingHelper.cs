using Domain.Constants;


namespace Application.Interfaces.Models
{
    public static class FinancialRoutingHelper
    {
        /// <summary>
        /// تتحقق من أن نوع الحساب المالي (صندوق نقدي، بنك، شبكة) متوافق محاسبياً مع طريقة الدفع المختارة
        /// </summary>
        public static bool IsAccountCompatibleWithMethod(int methodId, int accountTypeId)
        {
            if (methodId <= 0 || accountTypeId <= 0)
                return false;

            return methodId switch
            {
                // 1. الدفع النقدي (Cash) -> يذهب فقط لحساب من نوع صندوق نقدي (Cash)
                PaymentMethodConsts.Cash => accountTypeId == AccountTypeConsts.Cash,

                // 2. التحويل البنكي (BankTransfer) -> يذهب فقط لحساب من نوع بنك (Bank)
                PaymentMethodConsts.BankTransfer => accountTypeId == AccountTypeConsts.Bank,

                // 3. بطاقة الشبكة (CreditCard) -> تذهب لحساب بنكي (Bank) أو حساب شبكة/ائتمان (Credit)
                PaymentMethodConsts.CreditCard => accountTypeId == AccountTypeConsts.Bank
                                               || accountTypeId == AccountTypeConsts.Credit,

                // 4. أي طريقة دفع مستقبلية غير نقدية -> تقبل أي حساب غير الصندوق النقدي
                _ => accountTypeId != AccountTypeConsts.Cash
            };
        }
    }
}
