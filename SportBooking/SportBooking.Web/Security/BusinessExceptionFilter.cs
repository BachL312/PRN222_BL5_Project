using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SportBooking.BLL;

namespace SportBooking.Security;

public sealed class BusinessExceptionFilter(IModelMetadataProvider metadata) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var error = context.Exception;
        string message;
        if (error is BusinessException)
        {
            message = error.Message;
        }
        else if (PersistenceErrors.IsConflict(error))
        {
            message = "Dữ liệu vừa thay đổi hoặc giao dịch đã được ghi nhận. Kiểm tra lại trước khi thử tiếp.";
        }
        else
        {
            return;
        }

        context.Result = new ViewResult
        {
            ViewName = "BusinessError",
            StatusCode = 400,
            ViewData = new ViewDataDictionary<string>(metadata, context.ModelState) { Model = message }
        };
        context.ExceptionHandled = true;
    }
}
