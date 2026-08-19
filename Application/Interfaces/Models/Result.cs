namespace Application.Common.Models;

public class Result<T>
{
    public bool IsSuccess { get; }
    public T? Data { get; }
    public string? ErrorMessage { get; }
    public int StatusCode { get; }

    // 🌟 ميزة הـ ActionResponse السابقة دمجناها هنا (اختيارية)
    public bool WasAlreadyInRequestedState { get; }

    // 🌟 2. الرسالة العادية/التنبيه (تُستخدم عند النجاح أو الـ Idempotency)
    public string? Message { get; }

    // Constructor (مخفي، نستخدم الدوال لإنشائه)
    private Result(bool isSuccess, T? data, string? errorMessage, string? message, int statusCode, bool wasAlready)
    {
        IsSuccess = isSuccess;
        Data = data;
        ErrorMessage = errorMessage;
        Message = message;
        StatusCode = statusCode;
        WasAlreadyInRequestedState = wasAlready;
    }

    // 🟢 دالة النجاح (للـ Create / Update / Queries)
    public static Result<T> Success(T data ,int statusCode = 200, string message = "تمت العملية بنجاح") =>
        new(true, data, null,message ,statusCode, false);

    // 🟢 دالة النجاح مع ملاحظة (לلـ Deactivate / Reactivate)
    public static Result<T> SuccessWithNote(T data, bool wasAlreadyInState, string message = "") =>
        new(true, data,null ,message, 200, wasAlreadyInState);

    // 🔴 دالة الفشل (بديل NotFoundException و BadRequestException)
    public static Result<T> Failure(string errorMessage, int statusCode = 400) =>
        new(false, default, errorMessage, null, statusCode, false);


}