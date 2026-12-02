using CDIP.Application.Features.Imports.Create;
using Microsoft.AspNetCore.Mvc;

namespace CDIP.Api.Controllers;

[ApiController]
[Route("api/imports")]
public sealed class ImportsController : ControllerBase
{
    private readonly CreateImportHandler _createImportHandler;
    private readonly long _maxFileSizeBytes;

    public ImportsController(
        CreateImportHandler createImportHandler,
        IConfiguration configuration)
    {
        _createImportHandler = createImportHandler;

        _maxFileSizeBytes = configuration.GetValue<long>(
            "FileStorage:MaxFileSizeBytes");
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(
        typeof(CreateImportResult),
        StatusCodes.Status202Accepted)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CreateImportResult>> UploadAsync(
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file",
                detail: "A non-empty CSV file is required.");
        }

        if (Request.Form.Files.Count != 1)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file count",
                detail: "Exactly one file must be uploaded.");
        }

        if (file.Length > _maxFileSizeBytes)
        {
            return Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "File is too large",
                detail: "File size exceeds the allowed limit.");
        }

        await using var stream = file.OpenReadStream();

        var command = new CreateImportCommand(
            FileName: file.FileName,
            Content: stream);

        try
        {
            var result = await _createImportHandler.HandleAsync(
                command,
                cancellationToken);

            if (result.IsDuplicateUpload)
            {
                return Ok(result);
            }

            return Accepted(result);
        }
        catch (ArgumentException exception)
            when (exception.ParamName == "fileName")
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file name",
                detail: exception.Message);
        }
        catch (InvalidDataException)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file",
                detail: "The uploaded file could not be accepted.");
        }
    }
}