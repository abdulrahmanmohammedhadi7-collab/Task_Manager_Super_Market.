using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class User 
{
    public int UserId { get; set; }

    public string Username { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public bool IsActive { get; set; }

    public DateTime? LastLoginDate { get; set; }

    public int? FailedLoginAttempts { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual ICollection<AccountType> AccountTypeCreatedByNavigations { get; set; } = new List<AccountType>();

    public virtual ICollection<AccountType> AccountTypeDeactivatedByUsers { get; set; } = new List<AccountType>();

    public virtual ICollection<AccountType> AccountTypeUserModifiedNavigations { get; set; } = new List<AccountType>();

    public virtual ICollection<CashTransaction> CashTransactionCreatedByNavigations { get; set; } = new List<CashTransaction>();

    public virtual ICollection<CashTransaction> CashTransactionDeactivatedByUsers { get; set; } = new List<CashTransaction>();

    public virtual ICollection<CashTransaction> CashTransactionUserModifiedNavigations { get; set; } = new List<CashTransaction>();

    public virtual ICollection<CashTransaction> CashTransactionUsers { get; set; } = new List<CashTransaction>();

    public virtual ICollection<Category> CategoryCreatedByNavigations { get; set; } = new List<Category>();

    public virtual ICollection<Category> CategoryDeactivatedByUsers { get; set; } = new List<Category>();

    public virtual ICollection<Category> CategoryUserModifiedNavigations { get; set; } = new List<Category>();

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual ICollection<Currency> CurrencyCreatedByNavigations { get; set; } = new List<Currency>();

    public virtual ICollection<Currency> CurrencyDeactivatedByUsers { get; set; } = new List<Currency>();

    public virtual ICollection<Currency> CurrencyUserModifiedNavigations { get; set; } = new List<Currency>();

    public virtual ICollection<Customer> CustomerCreatedByNavigations { get; set; } = new List<Customer>();

    public virtual ICollection<Customer> CustomerDeactivatedByUsers { get; set; } = new List<Customer>();

    public virtual ICollection<Customer> CustomerUserModifiedNavigations { get; set; } = new List<Customer>();

    public virtual User? DeactivatedByUser { get; set; }

    public virtual ICollection<EventType> EventTypeCreatedByNavigations { get; set; } = new List<EventType>();

    public virtual ICollection<EventType> EventTypeDeactivatedByUsers { get; set; } = new List<EventType>();

    public virtual ICollection<EventType> EventTypeUserModifiedNavigations { get; set; } = new List<EventType>();

    public virtual ICollection<ExchangeRate> ExchangeRateCreatedByNavigations { get; set; } = new List<ExchangeRate>();

    public virtual ICollection<ExchangeRate> ExchangeRateDeactivatedByUsers { get; set; } = new List<ExchangeRate>();

    public virtual ICollection<ExchangeRate> ExchangeRateUserModifiedNavigations { get; set; } = new List<ExchangeRate>();

    public virtual ICollection<ExchangeRate> ExchangeRateUsers { get; set; } = new List<ExchangeRate>();

    public virtual ICollection<ExpenseCategory> ExpenseCategoryCreatedByNavigations { get; set; } = new List<ExpenseCategory>();

    public virtual ICollection<ExpenseCategory> ExpenseCategoryDeactivatedByUsers { get; set; } = new List<ExpenseCategory>();

    public virtual ICollection<ExpenseCategory> ExpenseCategoryUserModifiedNavigations { get; set; } = new List<ExpenseCategory>();

    public virtual ICollection<FinancialAccount> FinancialAccountCreatedByNavigations { get; set; } = new List<FinancialAccount>();

    public virtual ICollection<FinancialAccount> FinancialAccountDeactivatedByUsers { get; set; } = new List<FinancialAccount>();

    public virtual ICollection<FinancialAccount> FinancialAccountUserModifiedNavigations { get; set; } = new List<FinancialAccount>();

    public virtual ICollection<InventoryBalance> InventoryBalanceCreatedByNavigations { get; set; } = new List<InventoryBalance>();

    public virtual ICollection<InventoryBalance> InventoryBalanceUserModifiedNavigations { get; set; } = new List<InventoryBalance>();

    public virtual ICollection<InventoryLog> InventoryLogCreatedByNavigations { get; set; } = new List<InventoryLog>();

    public virtual ICollection<InventoryLog> InventoryLogDeactivatedByUsers { get; set; } = new List<InventoryLog>();

    public virtual ICollection<InventoryLog> InventoryLogUserModifiedNavigations { get; set; } = new List<InventoryLog>();

    public virtual ICollection<InventoryLog> InventoryLogUsers { get; set; } = new List<InventoryLog>();

    public virtual ICollection<InventoryReason> InventoryReasonCreatedByNavigations { get; set; } = new List<InventoryReason>();

    public virtual ICollection<InventoryReason> InventoryReasonDeactivatedByUsers { get; set; } = new List<InventoryReason>();

    public virtual ICollection<InventoryReason> InventoryReasonUserModifiedNavigations { get; set; } = new List<InventoryReason>();

    public virtual ICollection<User> InverseCreatedByNavigation { get; set; } = new List<User>();

    public virtual ICollection<User> InverseDeactivatedByUser { get; set; } = new List<User>();

    public virtual ICollection<User> InverseUserModifiedNavigation { get; set; } = new List<User>();

    public virtual ICollection<Location> LocationCreatedByNavigations { get; set; } = new List<Location>();

    public virtual ICollection<Location> LocationDeactivatedByUsers { get; set; } = new List<Location>();

    public virtual ICollection<Location> LocationUserModifiedNavigations { get; set; } = new List<Location>();

    public virtual ICollection<Order> OrderCreatedByNavigations { get; set; } = new List<Order>();

    public virtual ICollection<Order> OrderDeactivatedByUsers { get; set; } = new List<Order>();

    public virtual ICollection<OrderDetail> OrderDetailCreatedByNavigations { get; set; } = new List<OrderDetail>();

    public virtual ICollection<OrderDetail> OrderDetailDeactivatedByUsers { get; set; } = new List<OrderDetail>();

    public virtual ICollection<OrderDetail> OrderDetailUserModifiedNavigations { get; set; } = new List<OrderDetail>();

    public virtual ICollection<OrderReturn> OrderReturnCreatedByNavigations { get; set; } = new List<OrderReturn>();

    public virtual ICollection<OrderReturn> OrderReturnDeactivatedByUsers { get; set; } = new List<OrderReturn>();

    public virtual ICollection<OrderReturnItem> OrderReturnItemCreatedByNavigations { get; set; } = new List<OrderReturnItem>();

    public virtual ICollection<OrderReturnItem> OrderReturnItemDeactivatedByUsers { get; set; } = new List<OrderReturnItem>();

    public virtual ICollection<OrderReturnItem> OrderReturnItemUserModifiedNavigations { get; set; } = new List<OrderReturnItem>();

    public virtual ICollection<OrderReturn> OrderReturnReturnedByUsers { get; set; } = new List<OrderReturn>();

    public virtual ICollection<OrderReturn> OrderReturnUserModifiedNavigations { get; set; } = new List<OrderReturn>();

    public virtual ICollection<OrderStatus> OrderStatusCreatedByNavigations { get; set; } = new List<OrderStatus>();

    public virtual ICollection<OrderStatus> OrderStatusDeactivatedByUsers { get; set; } = new List<OrderStatus>();

    public virtual ICollection<OrderStatus> OrderStatusUserModifiedNavigations { get; set; } = new List<OrderStatus>();

    public virtual ICollection<OrderType> OrderTypeCreatedByNavigations { get; set; } = new List<OrderType>();

    public virtual ICollection<OrderType> OrderTypeDeactivatedByUsers { get; set; } = new List<OrderType>();

    public virtual ICollection<OrderType> OrderTypeUserModifiedNavigations { get; set; } = new List<OrderType>();

    public virtual ICollection<Order> OrderUserModifiedNavigations { get; set; } = new List<Order>();

    public virtual ICollection<Order> OrderUsers { get; set; } = new List<Order>();

    public virtual ICollection<PaymentMethod> PaymentMethodCreatedByNavigations { get; set; } = new List<PaymentMethod>();

    public virtual ICollection<PaymentMethod> PaymentMethodDeactivatedByUsers { get; set; } = new List<PaymentMethod>();

    public virtual ICollection<PaymentMethod> PaymentMethodUserModifiedNavigations { get; set; } = new List<PaymentMethod>();

    public virtual ICollection<PaymentStatus> PaymentStatusCreatedByNavigations { get; set; } = new List<PaymentStatus>();

    public virtual ICollection<PaymentStatus> PaymentStatusDeactivatedByUsers { get; set; } = new List<PaymentStatus>();

    public virtual ICollection<PaymentStatus> PaymentStatusUserModifiedNavigations { get; set; } = new List<PaymentStatus>();

    public virtual ICollection<Period> PeriodClosedByUsers { get; set; } = new List<Period>();

    public virtual ICollection<Period> PeriodCreatedByNavigations { get; set; } = new List<Period>();

    public virtual ICollection<Period> PeriodDeactivatedByUsers { get; set; } = new List<Period>();

    public virtual ICollection<PeriodEvent> PeriodEventCreatedByNavigations { get; set; } = new List<PeriodEvent>();

    public virtual ICollection<PeriodEvent> PeriodEventDeactivatedByUsers { get; set; } = new List<PeriodEvent>();

    public virtual ICollection<PeriodEvent> PeriodEventUserModifiedNavigations { get; set; } = new List<PeriodEvent>();

    public virtual ICollection<Period> PeriodOpenedByUsers { get; set; } = new List<Period>();

    public virtual ICollection<Period> PeriodUserModifiedNavigations { get; set; } = new List<Period>();

    public virtual ICollection<Permission> PermissionCreatedByNavigations { get; set; } = new List<Permission>();

    public virtual ICollection<Permission> PermissionDeactivatedByUsers { get; set; } = new List<Permission>();

    public virtual ICollection<PermissionGroup> PermissionGroupCreatedByNavigations { get; set; } = new List<PermissionGroup>();

    public virtual ICollection<PermissionGroup> PermissionGroupDeactivatedByUsers { get; set; } = new List<PermissionGroup>();

    public virtual ICollection<PermissionGroup> PermissionGroupUserModifiedNavigations { get; set; } = new List<PermissionGroup>();

    public virtual ICollection<Permission> PermissionUserModifiedNavigations { get; set; } = new List<Permission>();

    public virtual ICollection<Product> ProductCreatedByNavigations { get; set; } = new List<Product>();

    public virtual ICollection<Product> ProductDeactivatedByUsers { get; set; } = new List<Product>();

    public virtual ICollection<ProductPriceHistory> ProductPriceHistoryCreatedByNavigations { get; set; } = new List<ProductPriceHistory>();

    public virtual ICollection<ProductPriceHistory> ProductPriceHistoryDeactivatedByUsers { get; set; } = new List<ProductPriceHistory>();

    public virtual ICollection<ProductPriceHistory> ProductPriceHistoryUserModifiedNavigations { get; set; } = new List<ProductPriceHistory>();

    public virtual ICollection<ProductPriceHistory> ProductPriceHistoryUsers { get; set; } = new List<ProductPriceHistory>();

    public virtual ICollection<ProductUnit> ProductUnitCreatedByNavigations { get; set; } = new List<ProductUnit>();

    public virtual ICollection<ProductUnit> ProductUnitDeactivatedByUsers { get; set; } = new List<ProductUnit>();

    public virtual ICollection<ProductUnit> ProductUnitUserModifiedNavigations { get; set; } = new List<ProductUnit>();

    public virtual ICollection<Product> ProductUserModifiedNavigations { get; set; } = new List<Product>();

    public virtual ICollection<PromoType> PromoTypeCreatedByNavigations { get; set; } = new List<PromoType>();

    public virtual ICollection<PromoType> PromoTypeDeactivatedByUsers { get; set; } = new List<PromoType>();

    public virtual ICollection<PromoType> PromoTypeUserModifiedNavigations { get; set; } = new List<PromoType>();

    public virtual ICollection<Promotion> PromotionCreatedByNavigations { get; set; } = new List<Promotion>();

    public virtual ICollection<Promotion> PromotionDeactivatedByUsers { get; set; } = new List<Promotion>();

    public virtual ICollection<PromotionRule> PromotionRuleCreatedByNavigations { get; set; } = new List<PromotionRule>();

    public virtual ICollection<PromotionRule> PromotionRuleDeactivatedByUsers { get; set; } = new List<PromotionRule>();

    public virtual ICollection<PromotionRule> PromotionRuleUserModifiedNavigations { get; set; } = new List<PromotionRule>();

    public virtual ICollection<PromotionTarget> PromotionTargetCreatedByNavigations { get; set; } = new List<PromotionTarget>();

    public virtual ICollection<PromotionTarget> PromotionTargetDeactivatedByUsers { get; set; } = new List<PromotionTarget>();

    public virtual ICollection<PromotionTarget> PromotionTargetUserModifiedNavigations { get; set; } = new List<PromotionTarget>();

    public virtual ICollection<Promotion> PromotionUserModifiedNavigations { get; set; } = new List<Promotion>();

    public virtual ICollection<PurchaseInvoice> PurchaseInvoiceCreatedByNavigations { get; set; } = new List<PurchaseInvoice>();

    public virtual ICollection<PurchaseInvoice> PurchaseInvoiceDeactivatedByUsers { get; set; } = new List<PurchaseInvoice>();

    public virtual ICollection<PurchaseInvoiceDetail> PurchaseInvoiceDetailCreatedByNavigations { get; set; } = new List<PurchaseInvoiceDetail>();

    public virtual ICollection<PurchaseInvoiceDetail> PurchaseInvoiceDetailDeactivatedByUsers { get; set; } = new List<PurchaseInvoiceDetail>();

    public virtual ICollection<PurchaseInvoiceDetail> PurchaseInvoiceDetailUserModifiedNavigations { get; set; } = new List<PurchaseInvoiceDetail>();

    public virtual ICollection<PurchaseInvoiceType> PurchaseInvoiceTypeCreatedByNavigations { get; set; } = new List<PurchaseInvoiceType>();

    public virtual ICollection<PurchaseInvoiceType> PurchaseInvoiceTypeDeactivatedByUsers { get; set; } = new List<PurchaseInvoiceType>();

    public virtual ICollection<PurchaseInvoiceType> PurchaseInvoiceTypeUserModifiedNavigations { get; set; } = new List<PurchaseInvoiceType>();

    public virtual ICollection<PurchaseInvoice> PurchaseInvoiceUserModifiedNavigations { get; set; } = new List<PurchaseInvoice>();

    public virtual ICollection<PurchaseInvoice> PurchaseInvoiceUsers { get; set; } = new List<PurchaseInvoice>();

    public virtual ICollection<PurchaseReturn> PurchaseReturnCreatedByNavigations { get; set; } = new List<PurchaseReturn>();

    public virtual ICollection<PurchaseReturn> PurchaseReturnDeactivatedByUsers { get; set; } = new List<PurchaseReturn>();

    public virtual ICollection<PurchaseReturnItem> PurchaseReturnItemCreatedByNavigations { get; set; } = new List<PurchaseReturnItem>();

    public virtual ICollection<PurchaseReturnItem> PurchaseReturnItemDeactivatedByUsers { get; set; } = new List<PurchaseReturnItem>();

    public virtual ICollection<PurchaseReturnItem> PurchaseReturnItemUserModifiedNavigations { get; set; } = new List<PurchaseReturnItem>();

    public virtual ICollection<PurchaseReturn> PurchaseReturnUserModifiedNavigations { get; set; } = new List<PurchaseReturn>();

    public virtual ICollection<PurchaseReturn> PurchaseReturnUsers { get; set; } = new List<PurchaseReturn>();

    public virtual ICollection<Register> RegisterCreatedByNavigations { get; set; } = new List<Register>();

    public virtual ICollection<Register> RegisterDeactivatedByUsers { get; set; } = new List<Register>();

    public virtual ICollection<Register> RegisterUserModifiedNavigations { get; set; } = new List<Register>();

    public virtual ICollection<Role> RoleCreatedByNavigations { get; set; } = new List<Role>();

    public virtual ICollection<Role> RoleDeactivatedByUsers { get; set; } = new List<Role>();

    public virtual ICollection<RolePermission> RolePermissionCreatedByNavigations { get; set; } = new List<RolePermission>();

    public virtual ICollection<RolePermission> RolePermissionDeactivatedByUsers { get; set; } = new List<RolePermission>();

    public virtual ICollection<RolePermission> RolePermissionUserModifiedNavigations { get; set; } = new List<RolePermission>();

    public virtual ICollection<Role> RoleUserModifiedNavigations { get; set; } = new List<Role>();

    public virtual ICollection<Setting> SettingCreatedByNavigations { get; set; } = new List<Setting>();

    public virtual ICollection<Setting> SettingDeactivatedByUsers { get; set; } = new List<Setting>();

    public virtual ICollection<Setting> SettingUserModifiedNavigations { get; set; } = new List<Setting>();

    public virtual ICollection<Supplier> SupplierCreatedByNavigations { get; set; } = new List<Supplier>();

    public virtual ICollection<Supplier> SupplierDeactivatedByUsers { get; set; } = new List<Supplier>();

    public virtual ICollection<Supplier> SupplierUserModifiedNavigations { get; set; } = new List<Supplier>();

    public virtual ICollection<TaxClass> TaxClassCreatedByNavigations { get; set; } = new List<TaxClass>();

    public virtual ICollection<TaxClass> TaxClassDeactivatedByUsers { get; set; } = new List<TaxClass>();

    public virtual ICollection<TaxClass> TaxClassUserModifiedNavigations { get; set; } = new List<TaxClass>();

    public virtual ICollection<TaxRateHistory> TaxRateHistoryCreatedByNavigations { get; set; } = new List<TaxRateHistory>();

    public virtual ICollection<TaxRateHistory> TaxRateHistoryDeactivatedByUsers { get; set; } = new List<TaxRateHistory>();

    public virtual ICollection<TaxRateHistory> TaxRateHistoryUserModifiedNavigations { get; set; } = new List<TaxRateHistory>();

    public virtual ICollection<TransferDetail> TransferDetailCreatedByNavigations { get; set; } = new List<TransferDetail>();

    public virtual ICollection<TransferDetail> TransferDetailDeactivatedByUsers { get; set; } = new List<TransferDetail>();

    public virtual ICollection<TransferDetail> TransferDetailUserModifiedNavigations { get; set; } = new List<TransferDetail>();

    public virtual ICollection<TransferOrder> TransferOrderCreatedByNavigations { get; set; } = new List<TransferOrder>();

    public virtual ICollection<TransferOrder> TransferOrderDeactivatedByUsers { get; set; } = new List<TransferOrder>();

    public virtual ICollection<TransferOrder> TransferOrderUserModifiedNavigations { get; set; } = new List<TransferOrder>();

    public virtual ICollection<TransferOrder> TransferOrderUsers { get; set; } = new List<TransferOrder>();

    public virtual User UserModifiedNavigation { get; set; } = null!;

    public virtual ICollection<UserRole> UserRoleCreatedByNavigations { get; set; } = new List<UserRole>();

    public virtual ICollection<UserRole> UserRoleDeactivatedByUsers { get; set; } = new List<UserRole>();

    public virtual ICollection<UserRole> UserRoleUserModifiedNavigations { get; set; } = new List<UserRole>();

    public virtual ICollection<UserRole> UserRoleUsers { get; set; } = new List<UserRole>();

}
