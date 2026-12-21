using Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Portal.Services.SemanticKernelPlugins;
using Portal.DBServices;
using Portal.SemanticKernelModel;

namespace Portal.Services
{
    public class SemanticKernelServiceOpenAI : ISemanticKernelService
    {
        private readonly Kernel _kernel;
        private readonly IChatCompletionService _chatCompletionService;
        private readonly ILogger<SemanticKernelServiceOpenAI> _logger;
        private readonly IPortalItemService _portalItemService;
        private readonly IPortalCategoryServices _portalCategoryService;
        private readonly IPortalContentService _portalContentService;
        private readonly IPortalConfigurationService _portalConfigurationService;
        private readonly ReservationPlugin _reservationPlugin;

        public SemanticKernelServiceOpenAI(IConfiguration configuration, 
            ILogger<SemanticKernelServiceOpenAI> logger, 
            IPortalItemService portalItemService,
            IPortalCategoryServices portalCategoryService,
            IPortalContentService portalContentService,
            IPortalConfigurationService portalConfigurationService,
            ReservationPlugin reservationPlugin
            )
        {
            _logger = logger;
            _portalItemService = portalItemService;
            _portalCategoryService = portalCategoryService;
            _portalConfigurationService = portalConfigurationService;
            _portalContentService = portalContentService;
            _reservationPlugin = reservationPlugin;

            // Get OpenAI configuration from appsettings
            var openAIApiKey = configuration["OpenAI:ApiKey"];
            var openAIModel = configuration["OpenAI:Model"] ?? "gpt-4o-mini";
            var openAIEndpoint = configuration["OpenAI:Endpoint"]; // Optional: for vLLM or other OpenAI-compatible endpoints

            if (string.IsNullOrEmpty(openAIApiKey))
            {
                throw new InvalidOperationException("OpenAI API Key is not configured. Please set OpenAI:ApiKey in appsettings.");
            }

            // Initialize Semantic Kernel with OpenAI chat completion
            IKernelBuilder builder = Kernel.CreateBuilder();

            // If endpoint is provided, use custom OpenAI-compatible API (e.g., vLLM on RunPod)
            if (!string.IsNullOrEmpty(openAIEndpoint))
            {
                builder.AddOpenAIChatCompletion(
                    modelId: openAIModel,
                    apiKey: openAIApiKey,
                    endpoint: new Uri(openAIEndpoint)
                    );
                _logger.LogInformation($"Semantic Kernel initialized with custom OpenAI endpoint: {openAIEndpoint}, model: {openAIModel}");
            }
            else
            {
                // Use official OpenAI API
                builder.AddOpenAIChatCompletion(
                    modelId: openAIModel,
                    apiKey: openAIApiKey
                    );
                _logger.LogInformation($"Semantic Kernel initialized with OpenAI API, model: {openAIModel}");
            }

            _kernel = builder.Build();

            // Prepare the agent tools/plugins
            EnvInfoPlugin envInfo = new EnvInfoPlugin();
            ProductsPlugin productsPlugin = new ProductsPlugin(_portalItemService, _portalCategoryService, _portalConfigurationService);
            ContentsPlugin contentPlugin = new ContentsPlugin(_portalContentService);

            _kernel.Plugins.AddFromObject(envInfo);
            _kernel.Plugins.AddFromObject(productsPlugin);
            _kernel.Plugins.AddFromObject(contentPlugin);
            _kernel.Plugins.AddFromObject(_reservationPlugin);

            _chatCompletionService = _kernel.GetRequiredService<IChatCompletionService>();
        }

        public async Task<string> ProcessUserMessageAsync(string? userMessage, List<ChatMessage>? chatHistory = null)
        {
            try
            {
                OpenAIPromptExecutionSettings openAIPromptExecutionSettings = new()
                {
                    FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
                };

                // Create a chat history with system context about the car rental company
                var chatHistoryObj = new ChatHistory();
                chatHistoryObj.AddSystemMessage(@"You are an AI assistant for a car rental company. 
You provide helpful, accurate, and friendly responses about car rental services, pricing, fleet information, policies, and bookings.
Keep responses concise and professional.Maintain a chat friendly format in the responses and avoid markdown formatting.");

                // Add previous chat history if provided
                if (chatHistory != null && chatHistory.Count > 0)
                {
                    foreach (var msg in chatHistory)
                    {
                        if (msg.Role?.ToLower() == "user")
                        {
                            chatHistoryObj.AddUserMessage(msg.Content ?? string.Empty);
                        }
                        else if (msg.Role?.ToLower() == "assistant")
                        {
                            chatHistoryObj.AddAssistantMessage(msg.Content ?? string.Empty);
                        }
                    }
                }

                chatHistoryObj.AddUserMessage(userMessage ?? string.Empty);

                // Get response from OpenAI
                var response = await _chatCompletionService.GetChatMessageContentAsync(
                    chatHistoryObj,
                    executionSettings: openAIPromptExecutionSettings,
                    kernel: _kernel);

                return response.Content ?? "I apologize, but I could not generate a response. Please try again.";
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError($"Connection error with OpenAI: {ex.Message}");
                return "I'm unable to connect to the AI service right now. Please try again later or contact our support team.";
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error processing message with Semantic Kernel: {ex.Message}");
                return "An error occurred while processing your message. Please try again or contact our support team for assistance.";
            }
        }
    }
}
