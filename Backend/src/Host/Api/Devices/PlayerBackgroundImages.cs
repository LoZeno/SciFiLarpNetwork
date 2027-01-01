using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SciFiLarpNetwork.Backend.Api.Networks;
using SciFiLarpNetwork.Backend.Application.Networks;

namespace SciFiLarpNetwork.Backend.Api.Devices;

internal static class PlayerBackgroundImages
{
    extension(INetworkBackgroundImageService images)
    {
        /// <summary>Answers with the uploaded background image of a network that the player was let in to; a network without one
        /// uses its theme's image.</summary>
        public async Task<IActionResult> ServeAsync(ControllerBase controller, NetworkSummary network,
            CancellationToken cancellationToken)
        {
            var (request, response) = (controller.Request, controller.Response);
            var reference = network.BackgroundImage ?? throw NetworkErrors.ToApiException(NetworkOutcome.NotFound);

            // Neither address decides which image is served, so the browser revalidates each use; the image id is the
            // validator, so an unchanged image costs a 304 and no file read.
            var entityTag = new EntityTagHeaderValue($"\"{reference.ImageId:N}\"");
            response.Headers.CacheControl = "private, no-cache";
            response.GetTypedHeaders().ETag = entityTag;
            if (request.GetTypedHeaders().IfNoneMatch.Any(tag => tag.Compare(entityTag, useStrongComparison: false)
                    || tag.Equals(EntityTagHeaderValue.Any)))
            {
                return controller.StatusCode(StatusCodes.Status304NotModified);
            }

            var image = await images.GetImageAsync(reference.ImageId, cancellationToken)
                ?? throw NetworkErrors.ToApiException(NetworkOutcome.NotFound);
            response.Headers.XContentTypeOptions = "nosniff";
            return controller.File(image.Content, image.MediaType);
        }
    }
}
