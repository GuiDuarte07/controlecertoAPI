using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using ControleCerto.DTOs.CreditPurchase;
using ControleCerto.DTOs.Account;
using ControleCerto.DTOs.Category;
using ControleCerto.DTOs.CreditCard;
using ControleCerto.DTOs.Invoice;
using ControleCerto.DTOs.Investment;
using ControleCerto.DTOs.RecurringTransaction;
using ControleCerto.DTOs.TransferenceDTO;
using ControleCerto.DTOs.Transaction;
using ControleCerto.Enums;
using ControleCerto.Errors;
using ControleCerto.Modules.Mcp.DTOs;
using ControleCerto.Modules.Mcp.Models;
using ControleCerto.Modules.Mcp.Services.Interfaces;
using ControleCerto.Services.Interfaces;
using ControleCerto.Modules.Dashboard.Services;
using ControleCerto.Modules.TransactionAnalytics.DTOs;
using ControleCerto.Modules.TransactionAnalytics.Services;
using ControleCerto.Modules.InvestmentAnalytics.DTOs;
using ControleCerto.Modules.InvestmentAnalytics.Services;

namespace ControleCerto.Modules.Mcp.Services
{
    public class McpCommandService : IMcpCommandService
    {
        private readonly IToolRegistryService _toolRegistryService;
        private readonly IMcpAuthorizationService _mcpAuthorizationService;
        private readonly ITransactionService _transactionService;
        private readonly IAccountService _accountService;
        private readonly ICategoryService _categoryService;
        private readonly ICreditCardService _creditCardService;
        private readonly IInvestmentService _investmentService;
        private readonly IRecurringTransactionService _recurringTransactionService;
        private readonly IDashboardService _dashboardService;
        private readonly ITransactionAnalyticsService _transactionAnalyticsService;
        private readonly IInvestmentAnalyticsService _investmentAnalyticsService;
        private readonly ILogger<McpCommandService> _logger;
        private readonly JsonSerializerOptions _jsonSerializerOptions;

        public McpCommandService(
            IToolRegistryService toolRegistryService,
            IMcpAuthorizationService mcpAuthorizationService,
            ITransactionService transactionService,
            IAccountService accountService,
            ICategoryService categoryService,
            ICreditCardService creditCardService,
            IInvestmentService investmentService,
            IRecurringTransactionService recurringTransactionService,
            IDashboardService dashboardService,
            ITransactionAnalyticsService transactionAnalyticsService,
            IInvestmentAnalyticsService investmentAnalyticsService,
            ILogger<McpCommandService> logger)
        {
            _toolRegistryService = toolRegistryService;
            _mcpAuthorizationService = mcpAuthorizationService;
            _transactionService = transactionService;
            _accountService = accountService;
            _categoryService = categoryService;
            _creditCardService = creditCardService;
            _investmentService = investmentService;
            _recurringTransactionService = recurringTransactionService;
            _dashboardService = dashboardService;
            _transactionAnalyticsService = transactionAnalyticsService;
            _investmentAnalyticsService = investmentAnalyticsService;
            _logger = logger;
            _jsonSerializerOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
            _jsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        }

        public async Task<McpCommandResponse> ExecuteAsync(
            McpCommandRequest request,
            McpTokenClaims tokenClaims,
            CancellationToken cancellationToken = default)
        {
            var resource = NormalizeValue(request.Resource);
            var action = NormalizeValue(request.Action);

            if (string.IsNullOrWhiteSpace(resource) || string.IsNullOrWhiteSpace(action))
            {
                return McpCommandResponse.FromError("command", "Campos 'resource' e 'action' são obrigatórios.");
            }

            var tool = _toolRegistryService.GetByResourceAction(resource, action);
            if (tool is null)
            {
                return McpCommandResponse.FromError("command", $"Tool não encontrada para '{resource}/{action}'.");
            }

            if (!_mcpAuthorizationService.HasRequiredPermissions(tokenClaims, tool.RequiredPermissions))
            {
                return McpCommandResponse.FromError("authorization", "Usuário sem permissão para executar esta tool.");
            }

            _logger.LogInformation(
                "MCP command started. UserId={UserId}, Tool={ToolName}, Resource={Resource}, Action={Action}",
                tokenClaims.UserId,
                tool.Name,
                resource,
                action);

            McpCommandResponse response;

            try
            {
                var commandKey = $"{resource}:{action}";
                response = commandKey switch
                {
                    "transaction:list" => await ExecuteListTransactionsAsync(request.Payload, tokenClaims.UserId, cancellationToken),
                    "transaction:create" => await ExecuteCreateTransactionAsync(request.Payload, tokenClaims.UserId, cancellationToken),
                    "credit_purchase:create" => await ExecuteCreateCreditPurchaseAsync(request.Payload, tokenClaims.UserId, cancellationToken),
                    "transaction:update" => await ExecuteUpdateTransactionAsync(request.Payload, tokenClaims.UserId, cancellationToken),
                    "transaction:delete" => await ExecuteDeleteTransactionAsync(request.Payload, tokenClaims.UserId, cancellationToken),
                    "account:list" => await ExecuteListAccountsAsync(tokenClaims.UserId),
                    "category:list" => await ExecuteListCategoriesAsync(tokenClaims.UserId),
                    "credit_card:list" => await ExecuteListCreditCardsAsync(tokenClaims.UserId),
                    "dashboard:get" => await ExecuteGetDashboardAsync(request.Payload, tokenClaims.UserId),
                    "account:balances" => await ExecuteGetAccountBalancesAsync(tokenClaims.UserId),
                    "transaction:analytics" => await ExecuteGetTransactionAnalyticsAsync(request.Payload, tokenClaims.UserId, cancellationToken),
                    "credit_card:invoices" => await ExecuteListCreditCardInvoicesAsync(request.Payload, tokenClaims.UserId),
                    "recurring_transaction:list" => await ExecuteListRecurringTransactionsAsync(tokenClaims.UserId),
                    "investment:list" => await ExecuteListInvestmentsAsync(tokenClaims.UserId),
                    "investment:history" => await ExecuteGetInvestmentHistoryAsync(request.Payload, tokenClaims.UserId),
                    "investment:analytics" => await ExecuteGetInvestmentAnalyticsAsync(request.Payload, tokenClaims.UserId, cancellationToken),
                    "account:create" => await ExecuteCreateAccountAsync(request.Payload, tokenClaims.UserId),
                    "account:update" => await ExecuteUpdateAccountAsync(request.Payload, tokenClaims.UserId),
                    "category:create" => await ExecuteCreateCategoryAsync(request.Payload, tokenClaims.UserId),
                    "category:update" => await ExecuteUpdateCategoryAsync(request.Payload, tokenClaims.UserId),
                    "credit_card:create" => await ExecuteCreateCreditCardAsync(request.Payload, tokenClaims.UserId),
                    "credit_card:update" => await ExecuteUpdateCreditCardAsync(request.Payload, tokenClaims.UserId),
                    "investment:create" => await ExecuteCreateInvestmentAsync(request.Payload, tokenClaims.UserId),
                    "investment:update" => await ExecuteUpdateInvestmentAsync(request.Payload, tokenClaims.UserId),
                    "investment:deposit" => await ExecuteInvestmentMovementAsync(request.Payload, tokenClaims.UserId, "deposit"),
                    "investment:withdraw" => await ExecuteInvestmentMovementAsync(request.Payload, tokenClaims.UserId, "withdraw"),
                    "transaction:transfer" => await ExecuteCreateTransferAsync(request.Payload, tokenClaims.UserId),
                    "credit_card:pay_invoice" => await ExecutePayInvoiceAsync(request.Payload, tokenClaims.UserId),
                    _ => McpCommandResponse.FromError("command", "Tool registrada sem implementação.")
                };
            }
            catch (JsonException)
            {
                response = McpCommandResponse.FromError("payload", "Payload inválido para o comando solicitado.");
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "MCP command failed unexpectedly. UserId={UserId}, Resource={Resource}, Action={Action}",
                    tokenClaims.UserId,
                    resource,
                    action);

                response = McpCommandResponse.FromError("command", "Falha interna ao executar a tool MCP.");
            }

            if (response.Success)
            {
                _logger.LogInformation(
                    "MCP command succeeded. UserId={UserId}, Resource={Resource}, Action={Action}",
                    tokenClaims.UserId,
                    resource,
                    action);
            }
            else
            {
                _logger.LogWarning(
                    "MCP command failed. UserId={UserId}, Resource={Resource}, Action={Action}, Errors={Errors}",
                    tokenClaims.UserId,
                    resource,
                    action,
                    string.Join(" | ", response.Errors.Select(error => $"{error.Field}: {error.Message}")));
            }

            return response;
        }

        private async Task<McpCommandResponse> ExecuteListTransactionsAsync(
            JsonElement? payload,
            int userId,
            CancellationToken cancellationToken)
        {
            var deserializeError = TryDeserializePayload(payload, requiredPayload: false, out ListTransactionsPayload? model);
            if (deserializeError is not null)
            {
                return deserializeError;
            }

            model ??= new ListTransactionsPayload();

            var validationErrors = ValidateModel(model);
            if (validationErrors.Count > 0)
            {
                return McpCommandResponse.FromErrors(validationErrors);
            }

            var mode = string.IsNullOrWhiteSpace(model.Mode) ? "statement" : model.Mode.Trim().ToLowerInvariant();
            if (mode is not "invoice" and not "statement")
            {
                return McpCommandResponse.FromError("mode", "Campo 'mode' deve ser 'invoice' ou 'statement'.");
            }

            var endDate = model.EndDate ?? DateTime.UtcNow.Date;
            var startDate = model.StartDate ?? endDate.AddMonths(-1);

            if (startDate > endDate)
            {
                return McpCommandResponse.FromError("dateRange", "'startDate' não pode ser maior que 'endDate'.");
            }

            var result = await _transactionService.GetTransactionsAsync(
                userId,
                ToUtc(startDate),
                ToUtc(endDate),
                mode,
                model.AccountId,
                model.CardId,
                model.CategoryId,
                model.SearchText,
                model.Sort,
                model.PageNumber ?? 1,
                model.PageSize ?? 20);

            if (result.IsError)
            {
                return McpCommandResponse.FromError("command", result.Error.ErrorMessage);
            }

            return McpCommandResponse.FromSuccess(new ListTransactionsToolResponse
            {
                Transactions = result.Value
            });
        }

        private async Task<McpCommandResponse> ExecuteCreateTransactionAsync(
            JsonElement? payload,
            int userId,
            CancellationToken cancellationToken)
        {
            var deserializeError = TryDeserializePayload(payload, requiredPayload: true, out CreateTransactionPayload? model);
            if (deserializeError is not null || model is null)
            {
                return deserializeError ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            }

            var validationErrors = ValidateModel(model);
            if (validationErrors.Count > 0)
            {
                return McpCommandResponse.FromErrors(validationErrors);
            }

            if (!model.Type.HasValue)
            {
                return McpCommandResponse.FromError("type", "Campo 'type' não informado.");
            }

            if (model.Type is not TransactionTypeEnum.EXPENSE and not TransactionTypeEnum.INCOME)
            {
                return McpCommandResponse.FromError("type", "Campo 'type' deve ser EXPENSE ou INCOME.");
            }

            var request = new CreateTransactionRequest
            {
                AccountId = model.AccountId,
                Amount = model.Amount,
                PurchaseDate = ToUtc(model.PurchaseDate),
                Destination = model.Destination,
                Description = model.Description ?? string.Empty,
                Observations = model.Observations,
                CategoryId = model.CategoryId,
                Type = model.Type.Value,
                JustForRecord = model.JustForRecord ?? false
            };

            return await ToMcpResponseAsync(_transactionService.CreateTransactionAsync(request, userId));
        }

        private async Task<McpCommandResponse> ExecuteCreateCreditPurchaseAsync(
            JsonElement? payload,
            int userId,
            CancellationToken cancellationToken)
        {
            var deserializeError = TryDeserializePayload(payload, requiredPayload: true, out CreateCreditPurchasePayload? model);
            if (deserializeError is not null || model is null)
            {
                return deserializeError ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            }

            var validationErrors = ValidateModel(model);
            if (validationErrors.Count > 0)
            {
                return McpCommandResponse.FromErrors(validationErrors);
            }

            if (model.InstallmentsPaid != 0)
            {
                return McpCommandResponse.FromError("installmentsPaid", "Campo 'installmentsPaid' deve ser 0 na criação.");
            }

            var request = new CreateCreditPurchaseRequest
            {
                CreditCardId = model.CreditCardId,
                TotalAmount = model.TotalAmount,
                TotalInstallment = model.TotalInstallment,
                InstallmentsPaid = model.InstallmentsPaid,
                PurchaseDate = ToUtc(model.PurchaseDate),
                Destination = model.Destination,
                Description = model.Description,
                Observations = model.Observations,
                CategoryId = model.CategoryId
            };

            return await ToMcpResponseAsync(_creditCardService.CreateCreditPurchaseAsync(request, userId));
        }

        private async Task<McpCommandResponse> ExecuteUpdateTransactionAsync(
            JsonElement? payload,
            int userId,
            CancellationToken cancellationToken)
        {
            var deserializeError = TryDeserializePayload(payload, requiredPayload: true, out UpdateTransactionPayload? model);
            if (deserializeError is not null || model is null)
            {
                return deserializeError ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            }

            var validationErrors = ValidateModel(model);
            if (validationErrors.Count > 0)
            {
                return McpCommandResponse.FromErrors(validationErrors);
            }

            var hasAnyUpdateField = model.Amount.HasValue
                                    || model.PurchaseDate.HasValue
                                    || model.Destination is not null
                                    || model.Description is not null
                                    || model.Observations is not null
                                    || model.JustForRecord.HasValue
                                    || model.CategoryId.HasValue;

            if (!hasAnyUpdateField)
            {
                return McpCommandResponse.FromError("payload", "Informe ao menos um campo para atualização.");
            }

            var request = new UpdateTransactionRequest
            {
                Id = model.TransactionId,
                Amount = model.Amount,
                PurchaseDate = model.PurchaseDate.HasValue ? ToUtc(model.PurchaseDate.Value) : null,
                Destination = model.Destination,
                Description = model.Description,
                Observations = model.Observations,
                JustForRecord = model.JustForRecord,
                CategoryId = model.CategoryId
            };

            return await ToMcpResponseAsync(_transactionService.UpdateTransactionAsync(request, userId));
        }

        private async Task<McpCommandResponse> ExecuteDeleteTransactionAsync(
            JsonElement? payload,
            int userId,
            CancellationToken cancellationToken)
        {
            var deserializeError = TryDeserializePayload(payload, requiredPayload: true, out DeleteTransactionPayload? model);
            if (deserializeError is not null || model is null)
            {
                return deserializeError ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            }

            var validationErrors = ValidateModel(model);
            if (validationErrors.Count > 0)
            {
                return McpCommandResponse.FromErrors(validationErrors);
            }

            if (model.TransactionId > int.MaxValue)
            {
                return McpCommandResponse.FromError("transactionId", "Campo 'transactionId' excede o limite permitido.");
            }

            return await ToMcpResponseAsync(_transactionService.DeleteTransactionAsync((int)model.TransactionId, userId));
        }

        private async Task<McpCommandResponse> ExecuteListAccountsAsync(int userId)
        {
            return await ToMcpResponseAsync(_accountService.GetAccountsByUserIdAsync(userId));
        }

        private async Task<McpCommandResponse> ExecuteListCategoriesAsync(int userId)
        {
            return await ToMcpResponseAsync(_categoryService.GetAllCategoriesAsync(userId, null));
        }

        private async Task<McpCommandResponse> ExecuteListCreditCardsAsync(int userId)
        {
            return await ToMcpResponseAsync(_creditCardService.GetCreditCardInfo(userId));
        }

        private async Task<McpCommandResponse> ExecuteGetDashboardAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out DashboardSummaryPayload? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var validationErrors = ValidateModel(model);
            if (validationErrors.Count > 0) return McpCommandResponse.FromErrors(validationErrors);
            if (model.StartDate > model.EndDate) return McpCommandResponse.FromError("dateRange", "startDate não pode ser posterior a endDate.");
            return await ToMcpResponseAsync(_dashboardService.GetHomeDashboardAsync(userId, ToUtc(model.StartDate), ToUtc(model.EndDate)));
        }

        private async Task<McpCommandResponse> ExecuteGetAccountBalancesAsync(int userId)
        {
            return await ToMcpResponseAsync(_accountService.GetBalanceStatementAsync(userId, null, null));
        }

        private async Task<McpCommandResponse> ExecuteGetTransactionAnalyticsAsync(JsonElement? payload, int userId, CancellationToken cancellationToken)
        {
            var error = TryDeserializePayload(payload, true, out TransactionAnalyticsRequest? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            if (model.StartDate > model.EndDate) return McpCommandResponse.FromError("dateRange", "startDate não pode ser posterior a endDate.");
            return await ToMcpResponseAsync(_transactionAnalyticsService.GetAsync(model, userId, cancellationToken));
        }

        private async Task<McpCommandResponse> ExecuteListCreditCardInvoicesAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, false, out CreditCardInvoicesPayload? model);
            if (error is not null) return error;
            model ??= new CreditCardInvoicesPayload();
            var start = model.StartDate ?? DateTime.UtcNow.Date.AddMonths(-1);
            var end = model.EndDate ?? DateTime.UtcNow.Date.AddMonths(2);
            if (start > end) return McpCommandResponse.FromError("dateRange", "startDate não pode ser posterior a endDate.");
            return await ToMcpResponseAsync(_creditCardService.GetInvoicesByDateAsync(userId, start, end, model.CreditCardId));
        }

        private async Task<McpCommandResponse> ExecuteListRecurringTransactionsAsync(int userId)
        {
            var data = await _recurringTransactionService.GetRecurringTransactionsAsync(userId);
            return McpCommandResponse.FromSuccess(data);
        }

        private async Task<McpCommandResponse> ExecuteListInvestmentsAsync(int userId)
        {
            return await ToMcpResponseAsync(_investmentService.GetInvestmentsAsync(userId));
        }

        private async Task<McpCommandResponse> ExecuteGetInvestmentHistoryAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out InvestmentIdPayload? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var validationErrors = ValidateModel(model);
            if (validationErrors.Count > 0) return McpCommandResponse.FromErrors(validationErrors);
            return await ToMcpResponseAsync(_investmentService.GetInvestmentHistoryAsync(model.InvestmentId, userId));
        }

        private async Task<McpCommandResponse> ExecuteGetInvestmentAnalyticsAsync(JsonElement? payload, int userId, CancellationToken cancellationToken)
        {
            var error = TryDeserializePayload(payload, true, out InvestmentAnalyticsRequest? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            if (model.StartDate > model.EndDate) return McpCommandResponse.FromError("dateRange", "startDate não pode ser posterior a endDate.");
            return await ToMcpResponseAsync(_investmentAnalyticsService.GetAsync(model, userId, cancellationToken));
        }

        private async Task<McpCommandResponse> ExecuteCreateAccountAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out CreateAccountRequest? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var validationErrors = ValidateModel(model);
            return validationErrors.Count > 0 ? McpCommandResponse.FromErrors(validationErrors) : await ToMcpResponseAsync(_accountService.CreateAccountAsync(model, userId));
        }

        private async Task<McpCommandResponse> ExecuteUpdateAccountAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out UpdateAccountPayload? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var request = new UpdateAccountRequest { Id = model.AccountId, Balance = model.Balance, Description = model.Description, Bank = model.Bank, Color = model.Color };
            var validationErrors = ValidateModel(request);
            return validationErrors.Count > 0 ? McpCommandResponse.FromErrors(validationErrors) : await ToMcpResponseAsync(_accountService.UpdateAccountAsync(request, userId));
        }

        private async Task<McpCommandResponse> ExecuteCreateCategoryAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out CreateCategoryRequest? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var validationErrors = ValidateModel(model);
            return validationErrors.Count > 0 ? McpCommandResponse.FromErrors(validationErrors) : await ToMcpResponseAsync(_categoryService.CreateCategoryAsync(model, userId));
        }

        private async Task<McpCommandResponse> ExecuteUpdateCategoryAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out UpdateCategoryPayload? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var request = new UpdateCategoryRequest { Id = model.CategoryId, Name = model.Name, Icon = model.Icon, Color = model.Color, ParentId = model.ParentId };
            var validationErrors = ValidateModel(request);
            return validationErrors.Count > 0 ? McpCommandResponse.FromErrors(validationErrors) : await ToMcpResponseAsync(_categoryService.UpdateCategoryAsync(request, userId));
        }

        private async Task<McpCommandResponse> ExecuteCreateCreditCardAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out CreateCreditCardRequest? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var validationErrors = ValidateModel(model);
            return validationErrors.Count > 0 ? McpCommandResponse.FromErrors(validationErrors) : await ToMcpResponseAsync(_creditCardService.CreateCreditCardAsync(model, userId));
        }

        private async Task<McpCommandResponse> ExecuteUpdateCreditCardAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out UpdateCreditCardPayload? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var request = new UpdateCreditCardRequest { Id = model.CreditCardId, TotalLimit = model.TotalLimit, Description = model.Description };
            var validationErrors = ValidateModel(request);
            return validationErrors.Count > 0 ? McpCommandResponse.FromErrors(validationErrors) : await ToMcpResponseAsync(_creditCardService.UpdateCreditCardAsync(request, userId));
        }

        private async Task<McpCommandResponse> ExecuteCreateInvestmentAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out CreateInvestmentRequest? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            return await ToMcpResponseAsync(_investmentService.CreateInvestmentAsync(model, userId));
        }

        private async Task<McpCommandResponse> ExecuteUpdateInvestmentAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out UpdateInvestmentPayload? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var request = new UpdateInvestmentRequest { Id = model.InvestmentId, Name = model.Name, StartDate = model.StartDate, Description = model.Description };
            return await ToMcpResponseAsync(_investmentService.UpdateInvestmentAsync(request, userId));
        }

        private async Task<McpCommandResponse> ExecuteInvestmentMovementAsync(JsonElement? payload, int userId, string movement)
        {
            var error = TryDeserializePayload(payload, true, out InvestmentMovementPayload? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var request = new DepositInvestmentRequest { InvestmentId = model.InvestmentId, Amount = model.Amount, AccountId = model.AccountId, OccurredAt = model.OccurredAt, Note = model.Note };
            return movement == "deposit"
                ? await ToMcpResponseAsync(_investmentService.DepositAsync(request, userId))
                : await ToMcpResponseAsync(_investmentService.WithdrawAsync(request, userId));
        }

        private async Task<McpCommandResponse> ExecuteCreateTransferAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out CreateTransferenceRequest? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var validationErrors = ValidateModel(model);
            return validationErrors.Count > 0 ? McpCommandResponse.FromErrors(validationErrors) : await ToMcpResponseAsync(_transactionService.CreateTransferenceAsync(model, userId));
        }

        private async Task<McpCommandResponse> ExecutePayInvoiceAsync(JsonElement? payload, int userId)
        {
            var error = TryDeserializePayload(payload, true, out InvoicePaymentPayload? model);
            if (error is not null || model is null) return error ?? McpCommandResponse.FromError("payload", "Payload inválido.");
            var request = new CreteInvoicePaymentRequest
            {
                InvoiceId = model.InvoiceId,
                AccountId = model.AccountId,
                AmountPaid = model.AmountPaid,
                Description = model.Description,
                PaymentDate = model.PaymentDate,
                JustForRecord = model.JustForRecord
            };
            var validationErrors = ValidateModel(request);
            return validationErrors.Count > 0 ? McpCommandResponse.FromErrors(validationErrors) : await ToMcpResponseAsync(_creditCardService.PayInvoiceAsync(request, userId));
        }

        private static string NormalizeValue(string value)
        {
            return value.Trim().ToLowerInvariant();
        }

        private McpCommandResponse? TryDeserializePayload<T>(
            JsonElement? payload,
            bool requiredPayload,
            out T? model) where T : class, new()
        {
            model = null;

            if (!payload.HasValue || payload.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                if (requiredPayload)
                {
                    return McpCommandResponse.FromError("payload", "Payload é obrigatório para este comando.");
                }

                model = new T();
                return null;
            }

            if (payload.Value.ValueKind != JsonValueKind.Object)
            {
                return McpCommandResponse.FromError("payload", "Payload deve ser um objeto JSON.");
            }

            model = payload.Value.Deserialize<T>(_jsonSerializerOptions);

            if (model is null)
            {
                return McpCommandResponse.FromError("payload", "Não foi possível desserializar o payload.");
            }

            return null;
        }

        private static List<McpCommandError> ValidateModel(object model)
        {
            var validationResults = new List<ValidationResult>();
            var context = new ValidationContext(model);
            Validator.TryValidateObject(model, context, validationResults, validateAllProperties: true);

            return validationResults
                .SelectMany(result =>
                {
                    var members = result.MemberNames.Any()
                        ? result.MemberNames
                        : new[] { "payload" };

                    return members.Select(member => new McpCommandError
                    {
                        Field = ToCamelCase(member),
                        Message = result.ErrorMessage ?? "Campo inválido."
                    });
                })
                .ToList();
        }

        private static string ToCamelCase(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "payload";
            }

            if (value.Length == 1)
            {
                return value.ToLowerInvariant();
            }

            return char.ToLowerInvariant(value[0]) + value[1..];
        }

        private static DateTime ToUtc(DateTime value)
        {
            return value.Kind switch
            {
                DateTimeKind.Utc => value,
                DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
                _ => value.ToUniversalTime()
            };
        }

        private static async Task<McpCommandResponse> ToMcpResponseAsync<T>(Task<Result<T>> domainTask)
        {
            var domainResult = await domainTask;

            if (domainResult.IsSuccess)
            {
                return McpCommandResponse.FromSuccess(domainResult.Value);
            }

            return McpCommandResponse.FromError("command", domainResult.Error.ErrorMessage);
        }

        private sealed class DashboardSummaryPayload
        {
            [Required] public DateTime StartDate { get; set; }
            [Required] public DateTime EndDate { get; set; }
        }

        private sealed class CreditCardInvoicesPayload
        {
            public DateTime? StartDate { get; set; }
            public DateTime? EndDate { get; set; }
            public long? CreditCardId { get; set; }
        }

        private sealed class InvestmentIdPayload
        {
            [Range(1, long.MaxValue)] public long InvestmentId { get; set; }
        }

        private sealed class UpdateAccountPayload
        {
            [Range(1, int.MaxValue)] public int AccountId { get; set; }
            public double? Balance { get; set; }
            public string? Description { get; set; }
            public string? Bank { get; set; }
            public string? Color { get; set; }
        }

        private sealed class UpdateCategoryPayload
        {
            [Range(1, int.MaxValue)] public int CategoryId { get; set; }
            public string? Name { get; set; }
            public string? Icon { get; set; }
            public string? Color { get; set; }
            public long? ParentId { get; set; }
        }

        private sealed class UpdateCreditCardPayload
        {
            [Range(1, int.MaxValue)] public int CreditCardId { get; set; }
            public double? TotalLimit { get; set; }
            public string? Description { get; set; }
        }

        private sealed class UpdateInvestmentPayload
        {
            [Range(1, long.MaxValue)] public long InvestmentId { get; set; }
            public string? Name { get; set; }
            public DateTime? StartDate { get; set; }
            public string? Description { get; set; }
        }

        private sealed class InvestmentMovementPayload
        {
            [Range(1, long.MaxValue)] public long InvestmentId { get; set; }
            [Range(0.01, double.MaxValue)] public double Amount { get; set; }
            public long? AccountId { get; set; }
            public DateTime? OccurredAt { get; set; }
            public string? Note { get; set; }
        }

        private sealed class InvoicePaymentPayload
        {
            [Range(1, long.MaxValue)] public long InvoiceId { get; set; }
            [Range(0.01, double.MaxValue)] public double AmountPaid { get; set; }
            [Required, MaxLength(100)] public string Description { get; set; } = string.Empty;
            [Required] public DateTime PaymentDate { get; set; }
            [Range(1, long.MaxValue)] public long AccountId { get; set; }
            public bool JustForRecord { get; set; }
        }
    }
}
