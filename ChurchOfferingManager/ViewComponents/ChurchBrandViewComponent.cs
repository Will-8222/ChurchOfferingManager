
using ChurchOfferingManager.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.ViewComponents;

public class ChurchBrandViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _db;

    public ChurchBrandViewComponent(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var settings = await _db.ChurchSettings
            .AsNoTracking()
            .FirstOrDefaultAsync();

        return View(settings);
    }
}
