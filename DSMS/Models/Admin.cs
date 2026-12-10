namespace DSMS.Models
{
    public class Admin : User
    {
        public Admin(
            int userId,
            string fullName,
            string username)
            : base(userId, fullName, username)
        {
        }

        public override string GetRole()
        {
            return "Admin";
        }

        public override bool CanManagePayments()
        {
            return true;
        }

        public override bool CanManageUsers()
        {
            return true;
        }
    }
}