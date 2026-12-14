using Npgsql;
using CaseInvestigationManagementSystem.Models;
using CaseInvestigationManagementSystem.Repositories;
using Microsoft.AspNetCore.Identity;

public class UserRepository : IUserRepository
{
    private readonly NpgsqlConnection connection;
    private readonly IHttpContextAccessor _accessor;

    public UserRepository(
        IConfiguration config,
        IHttpContextAccessor accessor)
    {
        connection = new NpgsqlConnection(
            config.GetConnectionString("DefaultConnection"));
        _accessor = accessor;
    }

    public void Register(UserModel user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var username = user.username;
        var email = user.email;
        var password = user.password_hash;

        ArgumentException.ThrowIfNullOrWhiteSpace(username, nameof(user.username));
        ArgumentException.ThrowIfNullOrWhiteSpace(email, nameof(user.email));
        ArgumentException.ThrowIfNullOrWhiteSpace(password, nameof(user.password_hash));

        try
        {
            var hasher = new PasswordHasher<UserModel>();
            var hashedPassword = hasher.HashPassword(user, password);
            user.password_hash = hashedPassword;

            connection.Open();

            const string query = @"insert into public.""Users""
                (username,password_hash,email,role,is_active,created_at)
                values(@un,@pass,@email,@role,@isa,CURRENT_TIMESTAMP)";

            using var cmd = new NpgsqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@un", username);
            cmd.Parameters.AddWithValue("@pass", hashedPassword);
            cmd.Parameters.AddWithValue("@email", email);
            cmd.Parameters.AddWithValue("@role", "User");
            cmd.Parameters.AddWithValue("@isa", true);
            cmd.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }
        finally
        {
            connection.Close();
        }
    }

    public bool Login(UserModel user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var email = user.email;
        var providedPassword = user.password_hash;

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(providedPassword))
        {
            return false;
        }

        try
        {
            connection.Open();

            const string query =
                @"select * from public.""Users"" where email = @email and is_active = true";

            using var cmd = new NpgsqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@email", email);

            using var row = cmd.ExecuteReader();

            if (!row.Read())
                return false;

            var storedHash = row["password_hash"] as string;
            if (string.IsNullOrWhiteSpace(storedHash) ||
                !VerifyPassword(storedHash, providedPassword))
            {
                return false;
            }

            var username = row["username"] as string;
            var role = row["role"] as string;
            var httpContext = _accessor.HttpContext;

            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(role) ||
                httpContext is null)
            {
                return false;
            }

            httpContext.Session.SetInt32("user_id", row.GetInt32(0));
            httpContext.Session.SetString("username", username);
            httpContext.Session.SetString("role", role);
            httpContext.Session.SetString("email", email);

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return false;
        }
        finally
        {
            connection.Close();
        }
    }

    public bool IsUserExist(string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        try
        {
            connection.Open();

            const string query =
                @"select * from public.""Users"" where email = @email";

            using var cmd = new NpgsqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@email", email);

            using var reader = cmd.ExecuteReader();
            return reader.Read();
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return false;
        }
        finally
        {
            connection.Close();
        }
    }

    public bool VerifyPassword(string storedHash, string providedPassword)
    {
        var passwordHasher = new PasswordHasher<UserModel>();

        // A non-null user instance is required by the Identity API.
        var result = passwordHasher.VerifyHashedPassword(
            new UserModel(),
            storedHash,
            providedPassword);

        return result == PasswordVerificationResult.Success;
    }

    public List<UserModel> GetInvestigators()
    {
        var users = new List<UserModel>();

        try
        {
            connection.Open();

            const string query =
                @"select user_id, username from public.""Users""
                  where role = 'Investigator'";

            using var cmd = new NpgsqlCommand(query, connection);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                users.Add(new UserModel
                {
                    user_id = reader.GetInt32(0),
                    username = reader.IsDBNull(1)
                        ? null
                        : reader.GetString(1)
                });
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }
        finally
        {
            connection.Close();
        }

        return users;
    }
}
