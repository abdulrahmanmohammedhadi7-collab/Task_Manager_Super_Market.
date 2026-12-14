

namespace Application.Interfaces.Models
{
    /// <summary>
    /// مفاتيح الأقفال المعاملاتية الموحّدة (sp_getapplock) بترتيب هرمي حتمي لمنع الـ Deadlock عبر كل عمليات النظام:
    /// 01:PERIOD -> 02:DOC -> 03:PARTY (CUST/SUPP) -> 04:ACC -> 05:INV
    /// </summary>
    public static class LockKeys
    {
        // 01: الورديات ودرج الكاشير
        public static string Period(int periodId) => $"01:PERIOD:{periodId:D10}";
        public static string PeriodOpenUser(int userId) => $"01:PERIOD_USER:{userId:D10}";
        public static string PeriodOpenRegister(int registerId) => $"01:PERIOD_REG:{registerId:D10}";

        // 02: المستندات (منع الإلغاء المزدوج أو تداخل المرتجع مع الإلغاء)
        public static string OrderDocument(int orderId) => $"02:DOC:ORDER:{orderId:D10}";
        public static string PurchaseInvoiceDocument(int invoiceId) => $"02:DOC:PINV:{invoiceId:D10}";
        public static string TransferDocument(int transferId) => $"02:DOC:TRANSFER:{transferId:D10}";
        public static string PaymentBatchDocument(int batchId) => $"02:DOC:BATCH:{batchId:D10}";
        public static string CashTransactionDocument(int transactionId) => $"02:DOC:CASH:{transactionId:D10}";

        // 03: الأطراف (سقف الائتمان وتوزيع FIFO)
        public static string Customer(int customerId) => $"03:CUST:{customerId:D10}";
        public static string Supplier(int supplierId) => $"03:SUPP:{supplierId:D10}";

        // 04: الحسابات المالية (الخزينة والبنوك)
        public static string FinancialAccount(int accountId) => $"04:ACC:{accountId:D10}";

        // 05: المخزون وحساب متوسط التكلفة المرجّح (WAC)
        public static string InventoryProduct(int productId) => $"05:INV:{productId:D10}";
    }
}
