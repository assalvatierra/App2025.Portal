using Portal.Domain.Models;
using Microsoft.AspNetCore.Mvc;
using Portal.Controllers.Attributes;
using Portal.DBServices;
using Portal.Services;

namespace Portal.Controllers
{
    public class ArticlesController : Controller
    {
        private readonly ICtaBoxService _ctaBoxService;
        private readonly IPortalContentDataService _portalContentDataService;

        private class SeoMetadata
        {
            public string? Title { get; set; }
            public string? Description { get; set; }
            public string? Keywords { get; set; }
        }

        public ArticlesController(ICtaBoxService ctaBoxService, 
            IPortalContentDataService portalContentDataService)
        {
            _ctaBoxService = ctaBoxService;
            _portalContentDataService = portalContentDataService;
        }

        [HttpGet]
        [RateLimit]
        public async Task<IActionResult> Index(string viewName)
        {
            if (string.IsNullOrWhiteSpace(viewName))
            {
                return BadRequest("View name is required.");
            }

            await SetCtaBoxViewBag();
            return View(viewName);
        }

        [HttpGet]
        [Route("Articles/{viewName}")]
        [RateLimit]
        public async Task<IActionResult> Articles(string viewName)
        {
            if (string.IsNullOrWhiteSpace(viewName))
            {
                return BadRequest("View name is required.");
            }

            await SetCtaBoxViewBag();
            return View(viewName);
        }

        [HttpGet]
        [Route("Services/{viewName}")]
        [RateLimit]
        public async Task<IActionResult> Services(string viewName)
        {
            if (string.IsNullOrWhiteSpace(viewName))
            {
                return BadRequest("View name is required.");
            }

            await SetCtaBoxViewBag();
            return View("Services/" + viewName);
        }

        [HttpGet]
        [Route("Contents/{contentName}")]
        [RateLimit]
        public async Task<IActionResult> Contents(string contentName)
        {
            string viewName = "HtmlContent";
            if (string.IsNullOrWhiteSpace(contentName))
            {
                return BadRequest("Content name is required.");
            }

            var result = await _portalContentDataService.GetByContentNameAsync(contentName);
            var contentData = result.Item1;
            var content = result.Item2;
            if (contentData != null)
            {
                ViewBag.ContentData = contentData.DataValue;
            }
            if (contentData != null && !string.IsNullOrWhiteSpace(contentData.SeoData))
            {
                SeoMetadata? seo = System.Text.Json.JsonSerializer.Deserialize<SeoMetadata>(contentData.SeoData??"");
                if (seo != null)
                {
                    ViewBag.SeoTitle = seo.Title ?? content?.Name;
                    ViewBag.SeoDescription = seo.Description ?? content?.Name;
                    ViewBag.SeoKeywords = seo.Keywords ?? "";
                }
            }
            if (content != null)
            {
                ViewBag.ItemId = content.Id;
            }

            await SetCtaBoxViewBag();
            return View("Contents/" + viewName);
        }


        [HttpGet]
        [Route("Items/{itemName}")]
        [RateLimit]
        public async Task<IActionResult> Items(string itemName)
        {
            string viewName = "HtmlContent";
            if (string.IsNullOrWhiteSpace(itemName))
            {
                return BadRequest("Item name is required.");
            }

            var result = await _portalContentDataService.GetByItemNameAsync(itemName);
            var contentData = result.Item1;
            var item = result.Item2;

            if (contentData != null)
            {
                ViewBag.ContentData = contentData.DataValue;
            }
            if(contentData != null && !string.IsNullOrWhiteSpace(contentData.SeoData))
            {
                SeoMetadata? seo = System.Text.Json.JsonSerializer.Deserialize<SeoMetadata>(contentData.SeoData??"");
                if(seo != null)
                {
                    ViewBag.SeoTitle = seo.Title?? item?.Name;
                    ViewBag.SeoDescription = seo.Description??item?.Description;
                    ViewBag.SeoKeywords = seo.Keywords??"";
                }
            }
            if (item != null)
            {
                ViewBag.ItemId = item.Id;
            }

            await SetCtaBoxViewBag();
            return View("Contents/" + viewName);
        }


        private async Task SetCtaBoxViewBag()
        {
            var ctaBoxInfo = await _ctaBoxService.GetCtaBoxInfoAsync();
            ViewBag.CtaBox = ctaBoxInfo;
        }
    }
}
