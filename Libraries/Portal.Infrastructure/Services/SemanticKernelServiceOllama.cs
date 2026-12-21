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
    public class SemanticKernelServiceOllama : ISemanticKernelService
    {
        private readonly Kernel _kernel;
        private readonly IChatCompletionService _chatCompletionService;
        private readonly ILogger<SemanticKernelServiceOllama> _logger;
        private readonly IPortalItemService _portalItemService;
        private readonly IPortalCategoryServices _portalCategoryService;
        private readonly IPortalContentService _portalContentService;
        private readonly IPortalConfigurationService _portalConfigurationService;

        public SemanticKernelServiceOllama(IConfiguration configuration, 
            ILogger<SemanticKernelServiceOllama> logger, 
            IPortalItemService portalItemService,
            IPortalCategoryServices portalCategoryService,
            IPortalContentService portalContentService,
            IPortalConfigurationService portalConfigurationService
            )
        {
            _logger = logger;
            _portalItemService = portalItemService;
            _portalCategoryService = portalCategoryService;
            _portalConfigurationService = portalConfigurationService;
            _portalContentService = portalContentService;   

            // Get Ollama configuration from appsettings
            var ollamaEndpoint = configuration["Ollama:Endpoint"] ?? "http://localhost:11434";
            var ollamaModel = configuration["Ollama:Model"] ?? "llama2";

            // Initialize Semantic Kernel with Ollama chat completion
            IKernelBuilder builder = Kernel.CreateBuilder();
            builder.AddOllamaChatCompletion(
                modelId: ollamaModel,
                endpoint: new Uri(ollamaEndpoint)
                );

            _kernel = builder.Build();
            // Prepare the agent tools/plugins
            EnvInfoPlugin envInfo = new EnvInfoPlugin();
            ProductsPlugin productsPlugin = new ProductsPlugin(_portalItemService, _portalCategoryService, _portalConfigurationService);
            ContentsPlugin contentPlugin = new ContentsPlugin(_portalContentService);

            //string temp = await productsPlugin.GetProducts();
            //return temp;


            _kernel.Plugins.AddFromObject(envInfo);
            _kernel.Plugins.AddFromObject(productsPlugin);
            _kernel.Plugins.AddFromObject(contentPlugin);

            _chatCompletionService = _kernel.GetRequiredService<IChatCompletionService>();

            _logger.LogInformation($"Semantic Kernel initialized with Ollama endpoint: {ollamaEndpoint}, model: {ollamaModel}");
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
Do not perform any booking or reservation request. User can make booking in the homepage.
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

                // Get response from Ollama
                var response = await _chatCompletionService.GetChatMessageContentAsync(
                    chatHistoryObj,
                    executionSettings: openAIPromptExecutionSettings,
                    kernel: _kernel);

                return response.Content ?? "I apologize, but I could not generate a response. Please try again.";
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError($"Connection error with Ollama: {ex.Message}");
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
