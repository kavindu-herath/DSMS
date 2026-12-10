namespace DSMS.Models
{
    public abstract class User
    {
        public int UserId { get; private set; }
        public string FullName { get; private set; }
        public string Username { get; private set; }

        protected User(
            int userId,
            string fullName,
            string username)
        {
            UserId = userId;
            FullName = fullName;
            Username = username;
        }

        public abstract string GetRole();

        public abstract bool CanManagePayments();

        public abstract bool CanManageUsers();
    }
}