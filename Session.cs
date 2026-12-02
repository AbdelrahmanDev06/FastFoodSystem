using System.Data;
using Microsoft.Data.SqlClient;

namespace FastFoodPOS;

public enum UserRole { Cashier, Admin, Chef }

public static class Session
{
    public static string UserName { get; private set; } = "";
    public static UserRole Role { get; private set; } = UserRole.Cashier;
    public static bool IsAdmin => Role == UserRole.Admin;
    public static bool IsChef => Role == UserRole.Chef;

    public static bool TryLogin(string username, string password)
    {
        string sql = @"SELECT UserName, Role
                       FROM Users
                       WHERE UserName = @UserName
                         AND Password COLLATE Latin1_General_CS_AS = @Password";

        try
        {
            using SqlConnection con = new SqlConnection(Db.ConnectionString);
            using SqlCommand cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@UserName", SqlDbType.NVarChar, 50).Value = username.Trim();
            cmd.Parameters.Add("@Password", SqlDbType.NVarChar, 50).Value = password;

            con.Open();
            using SqlDataReader reader = cmd.ExecuteReader();
            if (!reader.Read()) return false;

            UserName = reader.GetString(0);
            Role = (UserRole)Enum.Parse(typeof(UserRole), reader.GetString(1));
            return true;
        }
        catch (SqlException ex)
        {
            Db.ShowError(ex);
            return false;
        }
    }

    public static void Clear()
    {
        UserName = "";
        Role = UserRole.Cashier;
    }
}
