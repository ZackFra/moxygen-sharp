using Apex.System;

namespace ConnectApi;

public partial class BinaryInput
{
    internal Blob Data;
    internal string ContentType, Filename;

    public BinaryInput(Blob blob, string contentType, string filename) { Data = blob; ContentType = contentType; Filename = filename; }
}

public class PhotoInput
{
    public int cropX { get; set; }
    public int cropY { get; set; }
    public int cropSize { get; set; }
    public string fileId { get; set; }
    public int versionNumber { get; set; }
}

public class Photo
{
    public string fullEmailPhotoUrl { get; set; }
    public string largePhotoUrl { get; set; }
    public string mediumPhotoUrl { get; set; }
    public string photoVersionId { get; set; }
    public string smallPhotoUrl { get; set; }
    public string standardEmailPhotoUrl { get; set; }
    public string url { get; set; }
}

public static partial class ChatterUsers
{
    public static Photo setPhoto(string communityId, string userId, BinaryInput fileUpload) => UserProfiles.setPhoto(communityId, userId, fileUpload);
    public static Photo setPhoto(string communityId, string userId, PhotoInput photo, BinaryInput fileUpload) => UserProfiles.setPhoto(communityId, userId, photo, fileUpload);
}

public static class UserProfiles
{
    public static Photo setPhoto(string communityId, string userId, BinaryInput fileUpload) => setPhoto(communityId, userId, null, fileUpload);

    public static Photo setPhoto(string communityId, string userId, PhotoInput photo, BinaryInput fileUpload)
    {
        if (Test.Running) throw new UnsupportedOperationException("ConnectApi methods are not supported in data siloed tests. Please use @IsTest(SeeAllData=true).");
        var url = "/profilephoto/" + userId;
        return new Photo { fullEmailPhotoUrl = url + "/F", largePhotoUrl = url + "/F", mediumPhotoUrl = url + "/M", smallPhotoUrl = url + "/T", standardEmailPhotoUrl = url + "/T", url = url };
    }
}
