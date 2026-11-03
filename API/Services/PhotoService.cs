using System;
using API.Helpers;
using API.Interfaces;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;

namespace API.Services;

public class PhotoService : IPhotoService
{
    private readonly Cloudinary _cloudinary;
    public PhotoService(IOptions<CloudinarySettings> config)
    {
        var account = new Account(
            config.Value.CloudName,
            config.Value.ApiKey,
            config.Value.ApiSecret
        );

        _cloudinary = new Cloudinary(account);

    }
    public async Task<DeletionResult> DeletePhotoAsync(string publicId)
    {
       var deleteParams = new DeletionParams(publicId);
       return await _cloudinary.DestroyAsync(deleteParams);
    }

    public async Task<ImageUploadResult> UploadPhotoAsync(IFormFile file)
    {
       var uploadResult = new ImageUploadResult();
       if(file.Length > 0){
            await using var stream = file.OpenReadStream();
            var uploadParams = new ImageUploadParams
            {
              File = new FileDescription(file.FileName, stream),
              Transformation = new Transformation().Height(500).Width(500).Crop("fill").Gravity("face"),
              Folder = "User-Photos-Test-Project"  
            };
            uploadResult = await _cloudinary.UploadAsync(uploadParams);
        }

        return uploadResult;
    }

    // ADD THIS NEW METHOD for the WebP MemoryStream
    public async Task<ImageUploadResult> UploadPhotoStreamAsync(Stream fileStream, string fileName)
    {
        var uploadResult = new ImageUploadResult();

        if (fileStream.Length > 0)
        {
            var uploadParams = new ImageUploadParams
            {
                // Cloudinary's FileDescription accepts a filename string and a stream
                File = new FileDescription(fileName, fileStream),
                Transformation = new Transformation().Height(500).Width(500).Crop("fill").Gravity("face"),
                Folder = "User-Photos-Test-Project"
            };
            uploadResult = await _cloudinary.UploadAsync(uploadParams);
        }

        return uploadResult;
    }
}
