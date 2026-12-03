using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc;

namespace CommUnity.Api.Pages
{
    public sealed class IndexModel(ApiRequestLog requestLog) : PageModel
    {
        public JsonResult OnGetLog()
        {
            Response.Headers.CacheControl = "no-store";
            return new JsonResult(requestLog.Snapshot());
        }
    }
}
