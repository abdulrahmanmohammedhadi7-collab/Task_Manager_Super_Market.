namespace API._ٌRequests
{
    public class CreatePermissionRequest
    {
       public required string PermissionCode { get; set; }
       public int GroupId { get; set; }
      public string? Description { get; set; }
    }
}
