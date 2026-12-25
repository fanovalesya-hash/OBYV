using Microsoft.EntityFrameworkCore.Query.Internal;
using OBYV.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OBYV
{
    public static class AppSession
    {
        public static User? CurrentUser { get; set; }

        public static bool IsGuest => CurrentUser == null;
        public static bool IsAuthorized => CurrentUser != null;
        public static bool IsManager => CurrentUser?.RoleId == 2;
        public static bool IsAdmin => CurrentUser?.RoleId == 1;

        public static bool CanUseCatalogFilters => IsAuthorized;
        public static bool CanCreateOrders => IsAuthorized;
        public static bool CanManageOrders => IsManager || IsAdmin;
        public static bool CanEditOrders => IsAdmin;

        public static string FullName =>
            CurrentUser == null
            ? "Гость"
            : $"{CurrentUser.LastName} {CurrentUser.FirstName} {CurrentUser.MiddleName}";
        public static string RoleName =>
            CurrentUser == null ? "Неавторизированный пользователь" : CurrentUser.Role.RoleName;
    

    }
}
