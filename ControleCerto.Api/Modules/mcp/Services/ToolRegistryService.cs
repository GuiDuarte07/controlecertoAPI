using System.Text.Json.Nodes;
using ControleCerto.Modules.Mcp.Models;
using ControleCerto.Modules.Mcp.Services.Interfaces;

namespace ControleCerto.Modules.Mcp.Services
{
    public class ToolRegistryService : IToolRegistryService
    {
        private static readonly IReadOnlyCollection<McpToolMetadata> ToolDefinitions = BuildToolDefinitions();

        public IReadOnlyCollection<McpToolMetadata> GetAllTools()
        {
            return ToolDefinitions;
        }

        public IReadOnlyCollection<McpToolMetadata> GetToolsForPermissions(IEnumerable<string> permissions)
        {
            var permissionSet = new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase);

            return ToolDefinitions
                .Where(tool => tool.RequiredPermissions.All(permissionSet.Contains))
                .ToArray();
        }

        public McpToolMetadata? GetByResourceAction(string resource, string action)
        {
            return ToolDefinitions.FirstOrDefault(tool =>
                string.Equals(tool.Resource, resource, StringComparison.OrdinalIgnoreCase)
                && string.Equals(tool.Action, action, StringComparison.OrdinalIgnoreCase));
        }

        public McpToolMetadata? GetByName(string name)
        {
            return ToolDefinitions.FirstOrDefault(tool =>
                string.Equals(tool.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private static IReadOnlyCollection<McpToolMetadata> BuildToolDefinitions()
        {
            return new[]
            {
                new McpToolMetadata
                {
                    Name = "list_transactions",
                    Resource = "transaction",
                    Action = "list",
                    Description = "Retorna as transações do usuário atual para auxiliar a construção de comandos.",
                    RequiredPermissions = new[] { "transactions.read" },
                    Parameters = JsonNode.Parse(
                        """
                        {
                          "type": "object",
                          "properties": {
                            "startDate": {
                              "type": "string",
                              "format": "date",
                              "description": "Data inicial no formato YYYY-MM-DD."
                            },
                            "endDate": {
                              "type": "string",
                              "format": "date",
                              "description": "Data final no formato YYYY-MM-DD."
                            },
                            "mode": {
                              "type": "string",
                              "enum": ["invoice", "statement"],
                              "description": "Modo de listagem."
                            },
                            "accountId": {
                              "type": "integer",
                              "description": "Filtro opcional por conta."
                            },
                            "cardId": {
                              "type": "integer",
                              "description": "Filtro opcional por cartão de crédito."
                            },
                            "categoryId": {
                              "type": "integer",
                              "description": "Filtro opcional por categoria."
                            },
                            "searchText": {
                              "type": "string",
                              "description": "Texto de busca em descrição e destino."
                            },
                            "sort": {
                              "type": "string",
                              "description": "Ordenação no formato 'campo asc|desc'."
                            },
                            "pageNumber": {
                              "type": "integer",
                              "minimum": 1
                            },
                            "pageSize": {
                              "type": "integer",
                              "minimum": 1,
                              "maximum": 100
                            }
                          },
                          "required": []
                        }
                        """)!
                },
                new McpToolMetadata
                {
                    Name = "create_transaction",
                    Resource = "transaction",
                    Action = "create",
                    Description = "Cria uma nova transação financeira para o usuário.",
                    RequiredPermissions = new[] { "transactions.create" },
                    Parameters = JsonNode.Parse(
                        """
                        {
                          "type": "object",
                          "properties": {
                            "accountId": {
                              "type": "integer",
                              "description": "ID da conta onde a transação será registrada."
                            },
                            "amount": {
                              "type": "number",
                              "description": "Valor da transação com duas casas decimais. Deve ser positivo."
                            },
                            "purchaseDate": {
                              "type": "string",
                              "format": "date",
                              "description": "Data da transação no formato YYYY-MM-DD."
                            },
                            "destination": {
                              "type": "string",
                              "description": "Descrição ou estabelecimento da transação."
                            },
                            "description": {
                              "type": "string",
                              "maxLength": 100,
                              "description": "Título da transação."
                            },
                            "observations": {
                              "type": "string",
                              "maxLength": 300,
                              "nullable": true,
                              "description": "Observações internas da transação."
                            },
                            "categoryId": {
                              "type": "integer",
                              "description": "ID da categoria associada."
                            },
                            "type": {
                              "type": "string",
                              "enum": ["EXPENSE", "INCOME"],
                              "description": "Tipo da transação: 'EXPENSE' deve ser usado para qualquer saída de dinheiro (despesa, gasto) e 'INCOME' para qualquer entrada de dinheiro (receita, salário). Para compras em cartão de crédito, use a tool 'create_credit_purchase' para garantir o registro correto das parcelas e impacto nos saldos das contas."
                            },
                            "justForRecord": {
                              "type": "boolean",
                              "description": "Indica se a transação é apenas para registro. Por padrão mantenha o campo false a não ser que o usuário explicitamente queira criar uma transação que não impacta nos saldos das contas."
                            }
                          },
                          "required": [
                            "accountId",
                            "amount",
                            "purchaseDate",
                            "destination",
                            "categoryId",
                            "type",
                            "justForRecord"
                          ]
                        }
                        """)!
                },
                new McpToolMetadata
                {
                    Name = "create_credit_purchase",
                    Resource = "credit_purchase",
                    Action = "create",
                    Description = "Cria uma compra no crédito para o usuário.",
                    RequiredPermissions = new[] { "transactions.create" },
                    Parameters = JsonNode.Parse(
                        """
                        {
                          "type": "object",
                          "properties": {
                            "creditCardId": {
                              "type": "integer",
                              "description": "ID do cartão de crédito usado na compra."
                            },
                            "totalAmount": {
                              "type": "number",
                              "description": "Valor total da compra no crédito. Deve ser positivo."
                            },
                            "totalInstallment": {
                              "type": "integer",
                              "minimum": 1,
                              "description": "Número total de parcelas."
                            },
                            "installmentsPaid": {
                              "type": "integer",
                              "enum": [0],
                              "description": "Número de parcelas já pagas. Deve ser 0 na criação."
                            },
                            "purchaseDate": {
                              "type": "string",
                              "format": "date",
                              "description": "Data da compra no formato YYYY-MM-DD."
                            },
                            "destination": {
                              "type": "string",
                              "description": "Descrição ou estabelecimento da compra."
                            },
                            "description": {
                              "type": "string",
                              "maxLength": 100,
                              "nullable": true,
                              "description": "Título da compra no crédito."
                            },
                            "observations": {
                              "type": "string",
                              "maxLength": 300,
                              "nullable": true,
                              "description": "Observações adicionais sobre a compra."
                            },
                            "categoryId": {
                              "type": "integer",
                              "description": "ID da categoria associada."
                            }
                          },
                          "required": [
                            "creditCardId",
                            "totalAmount",
                            "totalInstallment",
                            "installmentsPaid",
                            "purchaseDate",
                            "destination",
                            "categoryId"
                          ]
                        }
                        """)!
                },
                new McpToolMetadata
                {
                    Name = "update_transaction",
                    Resource = "transaction",
                    Action = "update",
                    Description = "Atualiza uma transação existente do usuário.",
                    RequiredPermissions = new[] { "transactions.update" },
                    Parameters = JsonNode.Parse(
                        """
                        {
                          "type": "object",
                          "properties": {
                            "transactionId": {
                              "type": "integer",
                              "description": "ID da transação que será atualizada."
                            },
                            "amount": {
                              "type": "number",
                              "nullable": true
                            },
                            "purchaseDate": {
                              "type": "string",
                              "format": "date",
                              "nullable": true
                            },
                            "destination": {
                              "type": "string",
                              "maxLength": 80,
                              "nullable": true
                            },
                            "description": {
                              "type": "string",
                              "maxLength": 100,
                              "nullable": true
                            },
                            "observations": {
                              "type": "string",
                              "maxLength": 300,
                              "nullable": true
                            },
                            "justForRecord": {
                              "type": "boolean",
                              "nullable": true
                            },
                            "categoryId": {
                              "type": "integer",
                              "nullable": true
                            }
                          },
                          "required": ["transactionId"]
                        }
                        """)!
                },
                new McpToolMetadata
                {
                    Name = "delete_transaction",
                    Resource = "transaction",
                    Action = "delete",
                    Description = "Remove uma transação do usuário.",
                    RequiredPermissions = new[] { "transactions.delete" },
                    Parameters = JsonNode.Parse(
                        """
                        {
                          "type": "object",
                          "properties": {
                            "transactionId": {
                              "type": "integer",
                              "description": "ID da transação que será excluída."
                            }
                          },
                          "required": ["transactionId"]
                        }
                        """)!
                },
                new McpToolMetadata
                {
                    Name = "list_accounts",
                    Resource = "account",
                    Action = "list",
                    Description = "Retorna as contas do usuário para permitir seleção por ID em outras tools.",
                    RequiredPermissions = new[] { "accounts.read" },
                    Parameters = JsonNode.Parse(
                        """
                        {
                          "type": "object",
                          "properties": {},
                          "required": []
                        }
                        """)!
                },
                new McpToolMetadata
                {
                    Name = "list_categories",
                    Resource = "category",
                    Action = "list",
                    Description = "Retorna as categorias disponíveis para o usuário.",
                    RequiredPermissions = new[] { "categories.read" },
                    Parameters = JsonNode.Parse(
                        """
                        {
                          "type": "object",
                          "properties": {},
                          "required": []
                        }
                        """)!
                },
                new McpToolMetadata
                {
                    Name = "list_credit_cards",
                    Resource = "credit_card",
                    Action = "list",
                    Description = "Retorna os cartões de crédito do usuário para permitir seleção por ID.",
                    RequiredPermissions = new[] { "credit_cards.read" },
                    Parameters = JsonNode.Parse(
                        """
                        {
                          "type": "object",
                          "properties": {},
                          "required": []
                        }
                        """)!
                },
                Tool("get_dashboard_summary", "dashboard", "get", "Retorna o resumo financeiro consolidado do período informado.", "dashboard.read", """{"type":"object","properties":{"startDate":{"type":"string","format":"date"},"endDate":{"type":"string","format":"date"}},"required":["startDate","endDate"]}"""),
                Tool("get_account_balances", "account", "balances", "Retorna o extrato consolidado de saldos das contas do usuário.", "accounts.read", """{"type":"object","properties":{},"required":[]}"""),
                Tool("get_transaction_analytics", "transaction", "analytics", "Retorna transações do período e período anterior para análise comparativa.", "transactions.read", """{"type":"object","properties":{"startDate":{"type":"string","format":"date"},"endDate":{"type":"string","format":"date"},"creditDateBasis":{"type":"string","enum":["invoice","purchase"]}},"required":["startDate","endDate"]}"""),
                Tool("list_credit_card_invoices", "credit_card", "invoices", "Lista faturas de cartão por período e, opcionalmente, por cartão.", "credit_cards.read", """{"type":"object","properties":{"startDate":{"type":"string","format":"date"},"endDate":{"type":"string","format":"date"},"creditCardId":{"type":"integer"}},"required":[]}"""),
                Tool("list_recurring_transactions", "recurring_transaction", "list", "Lista as transações recorrentes do usuário.", "recurring_transactions.read", """{"type":"object","properties":{},"required":[]}"""),
                Tool("list_investments", "investment", "list", "Lista os investimentos do usuário.", "investments.read", """{"type":"object","properties":{},"required":[]}"""),
                Tool("get_investment_history", "investment", "history", "Retorna o histórico de movimentações de um investimento.", "investments.read", """{"type":"object","properties":{"investmentId":{"type":"integer","minimum":1}},"required":["investmentId"]}"""),
                Tool("get_investment_analytics", "investment", "analytics", "Retorna indicadores de desempenho dos investimentos no período.", "investments.read", """{"type":"object","properties":{"startDate":{"type":"string","format":"date"},"endDate":{"type":"string","format":"date"},"investmentId":{"type":"integer","minimum":1}},"required":["startDate","endDate"]}"""),
                Tool("create_account", "account", "create", "Cria uma conta financeira.", "accounts.create", """{"type":"object","properties":{"balance":{"type":"number"},"description":{"type":"string","maxLength":100},"bank":{"type":"string"},"color":{"type":"string"}},"required":["balance","bank","color"]}"""),
                Tool("update_account", "account", "update", "Atualiza dados de uma conta existente.", "accounts.update", """{"type":"object","properties":{"accountId":{"type":"integer","minimum":1},"balance":{"type":"number"},"description":{"type":"string","maxLength":100},"bank":{"type":"string"},"color":{"type":"string"}},"required":["accountId"]}"""),
                Tool("create_category", "category", "create", "Cria uma categoria de receita ou despesa.", "categories.create", """{"type":"object","properties":{"parentId":{"type":"integer","nullable":true},"name":{"type":"string","maxLength":60},"icon":{"type":"string"},"billType":{"type":"string","enum":["EXPENSE","INCOME"]},"color":{"type":"string"},"limit":{"type":"number","nullable":true}},"required":["name","icon","billType","color"]}"""),
                Tool("update_category", "category", "update", "Atualiza uma categoria existente.", "categories.update", """{"type":"object","properties":{"categoryId":{"type":"integer","minimum":1},"name":{"type":"string","maxLength":60},"icon":{"type":"string"},"color":{"type":"string"},"parentId":{"type":"integer","nullable":true}},"required":["categoryId"]}"""),
                Tool("create_credit_card", "credit_card", "create", "Cadastra um cartão de crédito vinculado a uma conta.", "credit_cards.create", """{"type":"object","properties":{"totalLimit":{"type":"number","exclusiveMinimum":0},"description":{"type":"string","maxLength":100},"accountId":{"type":"integer","minimum":1},"closeDay":{"type":"integer","minimum":1,"maximum":31},"dueDay":{"type":"integer","minimum":1,"maximum":31},"skipWeekend":{"type":"boolean"}},"required":["totalLimit","accountId","closeDay","dueDay","skipWeekend"]}"""),
                Tool("update_credit_card", "credit_card", "update", "Atualiza limite ou descrição de um cartão de crédito.", "credit_cards.update", """{"type":"object","properties":{"creditCardId":{"type":"integer","minimum":1},"totalLimit":{"type":"number","exclusiveMinimum":0},"description":{"type":"string","maxLength":100}},"required":["creditCardId"]}"""),
                Tool("create_investment", "investment", "create", "Cria um investimento.", "investments.create", """{"type":"object","properties":{"name":{"type":"string"},"initialAmount":{"type":"number","minimum":0},"startDate":{"type":"string","format":"date"},"description":{"type":"string"}},"required":["name"]}"""),
                Tool("update_investment", "investment", "update", "Atualiza os dados cadastrais de um investimento.", "investments.update", """{"type":"object","properties":{"investmentId":{"type":"integer","minimum":1},"name":{"type":"string"},"startDate":{"type":"string","format":"date"},"description":{"type":"string"}},"required":["investmentId"]}"""),
                Tool("deposit_investment", "investment", "deposit", "Registra um aporte em um investimento.", "investments.update", """{"type":"object","properties":{"investmentId":{"type":"integer","minimum":1},"amount":{"type":"number","exclusiveMinimum":0},"accountId":{"type":"integer","nullable":true},"occurredAt":{"type":"string","format":"date-time"},"note":{"type":"string"}},"required":["investmentId","amount"]}"""),
                Tool("withdraw_investment", "investment", "withdraw", "Registra uma retirada de um investimento.", "investments.update", """{"type":"object","properties":{"investmentId":{"type":"integer","minimum":1},"amount":{"type":"number","exclusiveMinimum":0},"accountId":{"type":"integer","nullable":true},"occurredAt":{"type":"string","format":"date-time"},"note":{"type":"string"}},"required":["investmentId","amount"]}"""),
                Tool("create_transfer", "transaction", "transfer", "Transfere um valor entre duas contas do usuário.", "transactions.create", """{"type":"object","properties":{"amount":{"type":"number","exclusiveMinimum":0},"purchaseDate":{"type":"string","format":"date","description":"Data no formato ISO 8601."},"accountOriginId":{"type":"integer","minimum":1},"accountDestinyId":{"type":"integer","minimum":1},"description":{"type":"string","maxLength":100}},"required":["amount","purchaseDate","accountOriginId","accountDestinyId"]}"""),
                Tool("pay_credit_card_invoice", "credit_card", "pay_invoice", "Registra pagamento de uma fatura de cartão de crédito.", "credit_cards.update", """{"type":"object","properties":{"invoiceId":{"type":"integer","minimum":1},"amountPaid":{"type":"number","exclusiveMinimum":0},"description":{"type":"string","maxLength":100},"paymentDate":{"type":"string","format":"date"},"accountId":{"type":"integer","minimum":1},"justForRecord":{"type":"boolean"}},"required":["invoiceId","amountPaid","description","paymentDate","accountId"]}""")
            };
        }

        private static McpToolMetadata Tool(string name, string resource, string action, string description, string permission, string schema)
        {
            return new McpToolMetadata
            {
                Name = name,
                Resource = resource,
                Action = action,
                Description = description,
                RequiredPermissions = new[] { permission },
                Parameters = JsonNode.Parse(schema)!
            };
        }
    }
}
