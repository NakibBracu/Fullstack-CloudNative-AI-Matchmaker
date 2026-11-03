using CloudinaryDotNet.Actions;

namespace API.Interfaces;

public interface IPhotoService
{
   Task<ImageUploadResult> UploadPhotoAsync(IFormFile file);
   Task<DeletionResult> DeletePhotoAsync(string publicId);
   Task<ImageUploadResult> UploadPhotoStreamAsync(Stream fileStream, string fileName);
}
