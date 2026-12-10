namespace DSMS.Models
{
    public class InstructorUser : User
    {
        public int InstructorId { get; private set; }

        public InstructorUser(
            int userId,
            string fullName,
            string username,
            int instructorId)
            : base(userId, fullName, username)
        {
            InstructorId = instructorId;
        }

        public override string GetRole()
        {
            return "Instructor";
        }

        public override bool CanManagePayments()
        {
            return false;
        }

        public override bool CanManageUsers()
        {
            return false;
        }
    }
}