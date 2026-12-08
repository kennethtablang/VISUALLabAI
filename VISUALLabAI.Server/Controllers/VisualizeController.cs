using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Server.Controllers;

[ApiController]
[Route("api/visualize")]
public class VisualizeController(IStepGeneratorRegistry generators) : ControllerBase
{
    /// <summary>Runs the deterministic step generator for a topic (SRS §6.3, §8.3).</summary>
    [HttpPost("{topicKey}/steps")]
    [IgnoreAntiforgeryToken] // pure computation: no state changes
    public ActionResult<StepSequence> Steps(string topicKey, [FromBody] JsonElement input)
    {
        if (!generators.TryGet(topicKey, out var generator))
            return NotFound(new ProblemDetails { Title = $"No visualizer is registered for '{topicKey}'." });

        var validation = generator.Validate(input);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["input"] = validation.Errors.ToArray() })
            {
                Title = validation.Errors[0],
            });
        }

        return generator.Generate(input);
    }
}
