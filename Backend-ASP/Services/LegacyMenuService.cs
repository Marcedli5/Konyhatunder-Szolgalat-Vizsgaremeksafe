using Konyhatunder_Szolgalat_Vizsgaremek.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend_ASP.Services
{
    public class LegacyMenuService
    {
        private readonly VizsgaremekEtlapContext _context;

        public LegacyMenuService(VizsgaremekEtlapContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<DailyMenuOfferDto>> GetUpcomingDailyMenusAsync(int days = 7)
        {
            var start = DateOnly.FromDateTime(DateTime.Today);
            var end = start.AddDays(days);

            var dailyMenus = await _context.DailyMenus
                .AsNoTracking()
                .Include(dailyMenu => dailyMenu.MenuAvailabilities)
                    .ThenInclude(availability => availability.Menu)
                        .ThenInclude(menu => menu.MenuItems)
                            .ThenInclude(menuItem => menuItem.Food)
                .Where(dailyMenu => dailyMenu.MenuDate >= start && dailyMenu.MenuDate <= end)
                .OrderBy(dailyMenu => dailyMenu.MenuDate)
                .ToListAsync();

            return dailyMenus
                .Select(dailyMenu => new DailyMenuOfferDto(
                    dailyMenu.MenuDate,
                    dailyMenu.Note,
                    dailyMenu.MenuAvailabilities
                        .Where(availability => IsPublicMenuCode(availability.Menu.Code) && availability.Menu.IsActive != false)
                        .OrderBy(availability => availability.Menu.Code)
                        .Select(availability => CreateMenuOfferDto(
                            availability.MenuId,
                            availability.Menu,
                            availability.MaxQty,
                            dailyMenu.MenuDate))
                        .ToList()))
                .ToList();
        }

        public async Task<MenuOfferDto?> GetMenuOfferAsync(ulong menuId, DateOnly deliveryDate)
        {
            var dailyMenu = await _context.DailyMenus
                .AsNoTracking()
                .Include(item => item.MenuAvailabilities)
                    .ThenInclude(availability => availability.Menu)
                        .ThenInclude(menu => menu.MenuItems)
                            .ThenInclude(menuItem => menuItem.Food)
                .FirstOrDefaultAsync(item => item.MenuDate == deliveryDate);

            var availabilityForMenu = dailyMenu?.MenuAvailabilities.FirstOrDefault(availability =>
                availability.MenuId == menuId &&
                IsPublicMenuCode(availability.Menu.Code) &&
                availability.Menu.IsActive != false);
            if (availabilityForMenu is null)
            {
                return null;
            }

            return CreateMenuOfferDto(
                availabilityForMenu.MenuId,
                availabilityForMenu.Menu,
                availabilityForMenu.MaxQty,
                deliveryDate);
        }

        private static MenuOfferDto CreateMenuOfferDto(ulong menuId, Menu menu, uint? maxQuantity, DateOnly deliveryDate)
        {
            return new MenuOfferDto(
                menuId,
                menu.Code,
                menu.Code == "P" ? "Plusz ajánlat" : $"{menu.Code} menü",
                (int)menu.PriceFt,
                (int)(maxQuantity ?? 0),
                deliveryDate,
                menu.MenuItems
                    .OrderBy(menuItem => menuItem.CourseOrder)
                    .Select(menuItem => new MenuOfferFoodDto(menuItem.CourseOrder, menuItem.Food.Name))
                    .ToList());
        }

        private static bool IsPublicMenuCode(string code)
        {
            return code is "A" or "B" or "C" or "P";
        }
    }

    public record DailyMenuOfferDto(DateOnly DeliveryDate, string? Note, IReadOnlyList<MenuOfferDto> Offers);

    public record MenuOfferDto(
        ulong MenuId,
        string MenuCode,
        string DisplayName,
        int UnitPriceFt,
        int MaxQuantity,
        DateOnly DeliveryDate,
        IReadOnlyList<MenuOfferFoodDto> Foods);

    public record MenuOfferFoodDto(byte CourseOrder, string Name);
}
