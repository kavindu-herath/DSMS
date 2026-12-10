namespace DSMS.Models
{
    public class Receptionist : User
    {
        public Receptionist(
            int userId,
            string fullName,
            string username)
            : base(userId, fullName, username)
        {
        }

        public override string GetRole()
        {
            return "Receptionist";
        }

        public override bool CanManagePayments()
        {
            return true;
        }

        public override bool CanManageUsers()
        {
            return false;
        }
    }
}