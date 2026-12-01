using WaterRoute.Controls;
using WaterRoute.Models;
using Xunit;

namespace WaterRouteTester;

/// <summary>Правила доступа к разделам: набор пунктов меню зависит от роли.</summary>
public sealed class PageCatalogTests
{
    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Dispatcher)]
    [InlineData(UserRole.Storekeeper)]
    [InlineData(UserRole.Courier)]
    [InlineData(UserRole.Client)]
    public void GetNavigation_AnyRole_StartsWithDashboard(UserRole role)
    {
        var items = PageCatalog.GetNavigation(role);
        Assert.NotEmpty(items);
        Assert.Equal(PageId.Dashboard, items[0].Id);
    }

    [Fact]
    public void GetNavigation_Admin_HasUsersAndDirectories()
    {
        var ids = PageCatalog.GetNavigation(UserRole.Admin).Select(i => i.Id).ToList();
        Assert.Contains(PageId.Users, ids);
        Assert.Contains(PageId.Directories, ids);
        Assert.Contains(PageId.Reports, ids);
    }

    [Fact]
    public void GetNavigation_Courier_HasNoAdminSections()
    {
        var ids = PageCatalog.GetNavigation(UserRole.Courier).Select(i => i.Id).ToList();
        Assert.DoesNotContain(PageId.Users, ids);
        Assert.DoesNotContain(PageId.Directories, ids);
        Assert.Contains(PageId.Routes, ids);
    }

    [Fact]
    public void GetNavigation_Client_HasCatalogAndProfile()
    {
        var ids = PageCatalog.GetNavigation(UserRole.Client).Select(i => i.Id).ToList();
        Assert.Contains(PageId.Catalog, ids);
        Assert.Contains(PageId.Profile, ids);
        Assert.DoesNotContain(PageId.Stock, ids);
    }

    [Fact]
    public void GetNavigation_AllRoles_HaveReportsSection()
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            var ids = PageCatalog.GetNavigation(role).Select(i => i.Id).ToList();
            Assert.Contains(PageId.Reports, ids);
        }
    }

    [Fact]
    public void GetNavigation_NoDuplicateItems()
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            var ids = PageCatalog.GetNavigation(role).Select(i => i.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
    }

    [Fact]
    public void GetNavigation_TitlesAreFilled()
    {
        foreach (var role in Enum.GetValues<UserRole>())
            foreach (var item in PageCatalog.GetNavigation(role))
                Assert.False(string.IsNullOrWhiteSpace(item.Title));
    }
}
