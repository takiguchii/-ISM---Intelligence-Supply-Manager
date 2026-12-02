using System.Security.Cryptography;
using System.Text;
using ISM.Domain.Entities;
using ISM.Domain.Modules.Finance;
using ISM.Domain.Modules.Menu.Entities;
using ISM.Domain.Modules.Orders;
using ISM.Domain.Modules.Stock.Entities;
using ISM.Domain.Modules.Stock.Enums;
using ISM.Domain.Modules.Suppliers.Entities;
using Microsoft.EntityFrameworkCore;

namespace ISM.Infrastructure.Data.Context;

public static class DbSeeder
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Pbkdf2Iterations = 100_000;
    private const byte FormatVersion = 0x01;

    public static async Task SeedAsync(
        IsmDbContext context,
        string? initialPassword)
    {
        if (!await context.Restaurants.AnyAsync() && await TrySeedFromSqlFileAsync(context))
        {
            return;
        }

        // 0. Planos SaaS (Free / Pro / Enterprise)
        if (!await context.Plans.AnyAsync())
        {
            var plans = new List<Plan>
            {
                new()
                {
                    Name = "Free",
                    Description = "Plano trial básico para avaliação",
                    MaxUsers = 2,
                    MaxDishes = 10,
                    MaxProducts = 20,
                    MaxCategories = 3,
                    MonthlyPrice = 0,
                    IsActive = true
                },
                new()
                {
                    Name = "Pro",
                    Description = "Plano profissional para restaurantes em crescimento",
                    MaxUsers = 10,
                    MaxDishes = 100,
                    MaxProducts = 200,
                    MaxCategories = 15,
                    MonthlyPrice = 149.90m,
                    IsActive = true
                },
                new()
                {
                    Name = "Enterprise",
                    Description = "Plano ilimitado para redes e franquias",
                    MaxUsers = 100,
                    MaxDishes = 1000,
                    MaxProducts = 2000,
                    MaxCategories = 100,
                    MonthlyPrice = 499.90m,
                    IsActive = true
                }
            };
            await context.Plans.AddRangeAsync(plans);
            await context.SaveChangesAsync();
        }

        var planPro = await context.Plans.FirstOrDefaultAsync(p => p.Name == "Pro");
        var effectivePassword = string.IsNullOrWhiteSpace(initialPassword) ? "admin123" : initialPassword;

        // 1. Cadastra Restaurante padrão (se não existir)
        var restaurant = await context.Restaurants.FirstOrDefaultAsync();
        if (restaurant is null)
        {
            restaurant = new Restaurant
            {
                Name = "Maki Sushi Bar & Cozinha Oriental",
                CNPJ = "12345678000190",
                Created = DateTime.UtcNow,
                PlanId = planPro?.Id,
                TrialEndAtUtc = DateTime.UtcNow.AddDays(30),
                IsPlanActive = true
            };

            await context.Restaurants.AddAsync(restaurant);
            await context.SaveChangesAsync();
        }
        else if (restaurant.Name == "Gourmet ISM Restaurante & Bar")
        {
            restaurant.Name = "Maki Sushi Bar & Cozinha Oriental";
            await context.SaveChangesAsync();
        }

        // 2. Usuários padrão por cargo
        var defaultUsers = new[]
        {
            ("Super Administrador ISM", "admin@ism.com.br", "Admin"),
            ("Mariana Gerente", "gerente@ism.com.br", "Manager"),
            ("Chef Carlos Silva", "chef@ism.com.br", "Chef"),
            ("Lucas Garçom", "garcom@ism.com.br", "Waiter"),
            ("Ana Caixa", "caixa@ism.com.br", "Cashier")
        };
        var knownEmails = await context.Users
            .Where(user => defaultUsers.Select(seed => seed.Item2).Contains(user.Email))
            .Select(user => user.Email)
            .ToListAsync();
        var missingUsers = defaultUsers.Where(seed => !knownEmails.Contains(seed.Item2, StringComparer.OrdinalIgnoreCase))
            .Select(seed => new User
            {
                Name = seed.Item1,
                Email = seed.Item2,
                PasswordHash = HashPassword(effectivePassword),
                Role = seed.Item3,
                RestaurantId = restaurant.Id,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
        await context.Users.AddRangeAsync(missingUsers);
        await context.SaveChangesAsync();

        // 3. Fornecedores diversificados
        if (!await context.Suppliers.AnyAsync(s => s.RestaurantId == restaurant.Id))
        {
            var suppliers = new List<Supplier>
            {
                new()
                {
                    RestaurantId = restaurant.Id,
                    Name = "Distribuidora Grãos Brasil",
                    Category = "Grãos e Alimentos Secos",
                    Description = "Líder em distribuição de arroz, feijão, farinhas e grãos selecionados.",
                    Email = "pedidos@graosbrasil.com.br",
                    Phone = "(11) 99111-1001",
                    IsActive = true
                },
                new()
                {
                    RestaurantId = restaurant.Id,
                    Name = "Hortifruti da Serra",
                    Category = "Hortifrúti",
                    Description = "Verduras, legumes e frutas frescas com colheita e entrega diária.",
                    Email = "contato@hortifrutidaserra.com.br",
                    Phone = "(11) 99222-2002",
                    IsActive = true
                },
                new()
                {
                    RestaurantId = restaurant.Id,
                    Name = "Frigorífico Boi Nobre",
                    Category = "Carnes",
                    Description = "Cortes nobres bovinos, suínos e aves com certificado de qualidade.",
                    Email = "comercial@boinobre.com.br",
                    Phone = "(11) 99333-3003",
                    IsActive = true
                },
                new()
                {
                    RestaurantId = restaurant.Id,
                    Name = "Mar Fresco Pescados",
                    Category = "Frutos do Mar",
                    Description = "Peixes nobres, salmão importado, camarões e frutos do mar frescos.",
                    Email = "vendas@marfrescopescados.com.br",
                    Phone = "(13) 99444-4004",
                    IsActive = true
                },
                new()
                {
                    RestaurantId = restaurant.Id,
                    Name = "Laticínios Vale Real",
                    Category = "Laticínios",
                    Description = "Queijos artesanais, mussarela fatiada, leite, manteiga e derivados.",
                    Email = "sac@laticiniosvalereal.com.br",
                    Phone = "(11) 99555-5005",
                    IsActive = true
                },
                new()
                {
                    RestaurantId = restaurant.Id,
                    Name = "Bebidas Premium Paulista",
                    Category = "Bebidas",
                    Description = "Sucos naturais, refrigerantes, água mineral, vinhos e cervejas artesanais.",
                    Email = "atendimento@bebidaspremium.com.br",
                    Phone = "(11) 99666-6006",
                    IsActive = true
                },
                new()
                {
                    RestaurantId = restaurant.Id,
                    Name = "EcoPack Embalagens",
                    Category = "Embalagens",
                    Description = "Embalagens sustentáveis e biodegradáveis para delivery e salão.",
                    Email = "pedidos@ecopack.com.br",
                    Phone = "(11) 99777-7007",
                    IsActive = true
                }
            };

            await context.Suppliers.AddRangeAsync(suppliers);
            await context.SaveChangesAsync();
        }

        // 4. Insumos do Estoque (Mix completo e realista)
        var existingProducts = await context.Products.Where(p => p.RestaurantId == restaurant.Id).ToListAsync();
        var defaultProducts = new (string Name, string Unit, decimal Qty, decimal MinQty, decimal MaxQty, decimal Cost)[]
        {
            ("Arroz Agulhinha Tipo 1", "kg", 120m, 30m, 200m, 5.80m),
            ("Feijão Carioca Especial", "kg", 85m, 25m, 150m, 7.50m),
            ("Filé Mignon Bovino", "kg", 11.5m, 20m, 50m, 64.00m), // Crítico
            ("Picanha Bovina Nobre", "kg", 18m, 15m, 40m, 72.00m),
            ("Peito de Frango Resfriado", "kg", 50m, 15m, 80m, 18.50m),
            ("Salmão Fresco em Filé", "kg", 6m, 15m, 35m, 88.00m), // Crítico
            ("Camarão Rosa Médio Limpo", "kg", 14m, 10m, 30m, 78.00m),
            ("Polvo Limpo Congelado", "kg", 8m, 5m, 20m, 95.00m),
            ("Arroz Japonês Especial Koshihikari", "kg", 95m, 25m, 160m, 14.50m),
            ("Alga Marinha Nori (pacote 100 folhas)", "pct", 15m, 5m, 30m, 48.00m),
            ("Cream Cheese Gourmet Especial", "kg", 20m, 8m, 35m, 36.00m),
            ("Queijo Mussarela Fatiado", "kg", 35m, 10m, 60m, 38.00m),
            ("Queijo Parmesão Ralado Grosso", "kg", 12m, 4m, 25m, 68.00m),
            ("Tomate Italiano Fresco", "kg", 30m, 8m, 50m, 6.20m),
            ("Cebola Roxa", "kg", 22m, 5m, 40m, 4.90m),
            ("Abacate / Avocado Maduro", "kg", 16m, 6m, 30m, 12.00m),
            ("Batata Inglesa Especial", "kg", 65m, 20m, 100m, 4.20m),
            ("Azeite de Oliva Extra Virgem", "L", 16m, 5m, 30m, 42.00m),
            ("Leite Integral Pasteurizado", "L", 45m, 12m, 70m, 4.70m),
            ("Café Gourmet em Grãos", "kg", 14m, 4m, 25m, 52.00m),
            ("Laranja Pera Fresca", "kg", 60m, 15m, 90m, 3.80m),
            ("Maracujá Azedo Selecionado", "kg", 25m, 8m, 40m, 9.50m),
            ("Limão Tahiti Fresco", "kg", 35m, 10m, 50m, 5.00m),
            ("Farinha de Trigo Especial", "kg", 50m, 15m, 80m, 4.50m),
            ("Chocolate Meio Amargo Belga 70%", "kg", 18m, 6m, 30m, 58.00m),
            ("Sorvete Artesanal de Baunilha", "L", 15m, 5m, 25m, 32.00m),
            ("Frutas Vermelhas Congeladas", "kg", 14m, 5m, 25m, 44.00m),
            ("Doce de Leite Cremoso Gourmet", "kg", 16m, 5m, 25m, 28.00m),
            ("Banana Prata Fresca", "kg", 30m, 10m, 45m, 5.50m),
            ("Cerveja Artesanal IPA 500ml", "un", 72m, 24m, 120m, 9.80m),
            ("Vinho Tinto Cabernet Sauvignon Reserva", "un", 36m, 12m, 60m, 45.00m),
            ("Chá Verde Japonês Especial", "kg", 8m, 2m, 15m, 42.00m)
        };

        var productsToInsert = new List<Product>();
        foreach (var p in defaultProducts)
        {
            if (!existingProducts.Any(ep => ep.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase)))
            {
                productsToInsert.Add(new Product
                {
                    RestaurantId = restaurant.Id,
                    Name = p.Name,
                    Unit = p.Unit,
                    CurrentQuantity = p.Qty,
                    MinimumQuantity = p.MinQty,
                    MaximumQuantity = p.MaxQty,
                    AverageCost = p.Cost,
                    IsActive = true
                });
            }
        }
        if (productsToInsert.Count > 0)
        {
            await context.Products.AddRangeAsync(productsToInsert);
            await context.SaveChangesAsync();
            existingProducts = await context.Products.Where(p => p.RestaurantId == restaurant.Id).ToListAsync();
        }

        // 5. Categorias do Cardápio
        var existingCategories = await context.Categories.Where(c => c.RestaurantId == restaurant.Id).ToListAsync();
        var defaultCategories = new (string Name, int Order)[]
        {
            ("Entradas & Petiscos", 1),
            ("Pratos Principais & Grelhados", 2),
            ("Cozinha Oriental & Sushis", 3),
            ("Sobremesas", 4),
            ("Bebidas & Cafeteria", 5)
        };

        var categoriesToInsert = new List<Category>();
        foreach (var c in defaultCategories)
        {
            if (!existingCategories.Any(ec => ec.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase)))
            {
                categoriesToInsert.Add(new Category
                {
                    RestaurantId = restaurant.Id,
                    Name = c.Name,
                    DisplayOrder = c.Order,
                    IsActive = true
                });
            }
        }
        if (categoriesToInsert.Count > 0)
        {
            await context.Categories.AddRangeAsync(categoriesToInsert);
            await context.SaveChangesAsync();
            existingCategories = await context.Categories.Where(c => c.RestaurantId == restaurant.Id).ToListAsync();
        }

        var catEntrada = existingCategories.FirstOrDefault(c => c.Name.Contains("Entrada")) ?? existingCategories[0];
        var catPrincipal = existingCategories.FirstOrDefault(c => c.Name.Contains("Principal")) ?? existingCategories[0];
        var catOriental = existingCategories.FirstOrDefault(c => c.Name.Contains("Oriental") || c.Name.Contains("Sushi")) ?? existingCategories[0];
        var catSobremesa = existingCategories.FirstOrDefault(c => c.Name.Contains("Sobremesa")) ?? existingCategories[0];
        var catBebidas = existingCategories.FirstOrDefault(c => c.Name.Contains("Bebida")) ?? existingCategories[0];

        // 6. Pratos e Fichas Técnicas com Fotos Unsplash de Alta Resolução
        var existingDishes = await context.Dishes.Where(d => d.RestaurantId == restaurant.Id).ToListAsync();
        var dishDefinitions = new[]
        {
            // Entradas
            (
                Name: "Bruschetta Italiana Rústica",
                Category: catEntrada,
                Desc: "Pão italiano tostado com cobertura de tomates frescos marinados no azeite de oliva extra virgem e queijo mussarela gratinado.",
                Price: 28.00m, Cost: 8.50m, Highlight: true, Order: 1,
                Image: "https://images.unsplash.com/photo-1572695157366-5e585ab2b69f?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Tomate Italiano Fresco", 0.15m), ("Queijo Mussarela Fatiado", 0.08m), ("Azeite de Oliva Extra Virgem", 0.03m) }
            ),
            (
                Name: "Tartar de Salmão com Avocado",
                Category: catEntrada,
                Desc: "Salmão fresco picado na ponta da faca com cubos de avocado temperados, raspas de limão siciliano e azeite trufado.",
                Price: 48.00m, Cost: 16.50m, Highlight: true, Order: 2,
                Image: "https://images.unsplash.com/photo-1534422298391-e4f8c172dddb?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Salmão Fresco em Filé", 0.14m), ("Abacate / Avocado Maduro", 0.08m), ("Azeite de Oliva Extra Virgem", 0.02m) }
            ),
            (
                Name: "Carpaccio Bovino Trufado",
                Category: catEntrada,
                Desc: "Finas lâminas de filé mignon cru temperadas com azeite de oliva, alcaparras, rúcula e lascas de queijo parmesão.",
                Price: 46.00m, Cost: 14.80m, Highlight: false, Order: 3,
                Image: "https://images.unsplash.com/photo-1544025162-d76694265947?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Filé Mignon Bovino", 0.12m), ("Queijo Parmesão Ralado Grosso", 0.04m), ("Azeite de Oliva Extra Virgem", 0.03m) }
            ),
            (
                Name: "Guioza Suína Artesanal (6 un)",
                Category: catEntrada,
                Desc: "Pastéis japoneses recheados com lombo suíno temperado e legumes selecionados, tostados na chapa e servidos com molho ponzu.",
                Price: 34.00m, Cost: 9.80m, Highlight: false, Order: 4,
                Image: "https://images.unsplash.com/photo-1496116218417-1a781b1c416c?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Farinha de Trigo Especial", 0.10m), ("Cebola Roxa", 0.05m), ("Azeite de Oliva Extra Virgem", 0.02m) }
            ),
            (
                Name: "Ceviche Peruano Clássico",
                Category: catEntrada,
                Desc: "Cubos de peixe fresco marinados em leite de tigre cítrico com cebola roxa, coentro fresco e pimenta dedo-de-moça.",
                Price: 52.00m, Cost: 17.20m, Highlight: true, Order: 5,
                Image: "https://images.unsplash.com/photo-1535400255456-984241443b29?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Salmão Fresco em Filé", 0.12m), ("Camarão Rosa Médio Limpo", 0.05m), ("Cebola Roxa", 0.06m), ("Limão Tahiti Fresco", 0.08m) }
            ),

            // Pratos Principais & Grelhados
            (
                Name: "Filé Mignon ao Molho Madeira",
                Category: catPrincipal,
                Desc: "Medalhão nobre de filé mignon grelhado na manteiga com redução de vinho madeira, servido com arroz branco soltinho e batatas coradas.",
                Price: 78.90m, Cost: 28.50m, Highlight: true, Order: 6,
                Image: "https://images.unsplash.com/photo-1558030006-450675393462?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Filé Mignon Bovino", 0.25m), ("Arroz Agulhinha Tipo 1", 0.15m), ("Batata Inglesa Especial", 0.15m), ("Azeite de Oliva Extra Virgem", 0.03m) }
            ),
            (
                Name: "Salmão Nobre Grelhado",
                Category: catPrincipal,
                Desc: "Posta de salmão fresco grelhado com crosta de ervas finas e legumes nobres salteados no azeite extra virgem.",
                Price: 89.00m, Cost: 35.00m, Highlight: true, Order: 7,
                Image: "https://images.unsplash.com/photo-1467003909585-2f8a72700288?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Salmão Fresco em Filé", 0.25m), ("Azeite de Oliva Extra Virgem", 0.04m), ("Batata Inglesa Especial", 0.10m) }
            ),
            (
                Name: "Risoto de Camarão e Limão Siciliano",
                Category: catPrincipal,
                Desc: "Arroz arbóreo preparado lentamente em caldo de crustáceos com camarões rosa salteados, toque de limão siciliano e parmesão grana.",
                Price: 74.00m, Cost: 24.50m, Highlight: true, Order: 8,
                Image: "https://images.unsplash.com/photo-1633964913295-ceb43826e7c9?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Camarão Rosa Médio Limpo", 0.18m), ("Arroz Agulhinha Tipo 1", 0.15m), ("Queijo Parmesão Ralado Grosso", 0.05m), ("Limão Tahiti Fresco", 0.04m) }
            ),
            (
                Name: "Picanha Nobre Grelhada na Brasa",
                Category: catPrincipal,
                Desc: "Corte nobre de picanha grelhada com sal grosso servida com arroz branco, farofa de ovos e vinagrete especial da casa.",
                Price: 84.90m, Cost: 31.00m, Highlight: true, Order: 9,
                Image: "https://images.unsplash.com/photo-1594041680534-e8c8cdebd659?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Picanha Bovina Nobre", 0.25m), ("Arroz Agulhinha Tipo 1", 0.15m), ("Tomate Italiano Fresco", 0.08m), ("Cebola Roxa", 0.05m) }
            ),
            (
                Name: "Prato Executivo Tradicional ISM",
                Category: catPrincipal,
                Desc: "Arroz branco soltinho, feijão carioca temperado, filé de frango grelhado e vinagrete de tomate fresco.",
                Price: 34.90m, Cost: 11.80m, Highlight: false, Order: 10,
                Image: "https://images.unsplash.com/photo-1546069901-ba9599a7e63c?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Arroz Agulhinha Tipo 1", 0.20m), ("Feijão Carioca Especial", 0.15m), ("Peito de Frango Resfriado", 0.20m), ("Tomate Italiano Fresco", 0.08m) }
            ),
            (
                Name: "Polvo Grelhado com Batatas ao Murro",
                Category: catPrincipal,
                Desc: "Tentáculos de polvo cozidos no ponto e finalizados na brasa com azeite de páprica doce e batatas ao murro douradas.",
                Price: 98.00m, Cost: 38.00m, Highlight: true, Order: 11,
                Image: "https://images.unsplash.com/photo-1565680018434-b513d5e5fd47?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Polvo Limpo Congelado", 0.25m), ("Batata Inglesa Especial", 0.20m), ("Azeite de Oliva Extra Virgem", 0.05m) }
            ),

            // Cozinha Oriental & Sushis
            (
                Name: "Combinado Chef Especial (24 peças)",
                Category: catOriental,
                Desc: "Seleção premium do chef: 8 fatias de sashimi de salmão, 4 niguiris de salmão maçaricado, 4 uramakis e 8 hot rolls crocantes.",
                Price: 108.00m, Cost: 36.00m, Highlight: true, Order: 12,
                Image: "https://images.unsplash.com/photo-1579871494447-9811cf80d66c?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Salmão Fresco em Filé", 0.28m), ("Arroz Japonês Especial Koshihikari", 0.20m), ("Alga Marinha Nori (pacote 100 folhas)", 0.04m), ("Cream Cheese Gourmet Especial", 0.05m) }
            ),
            (
                Name: "Hot Roll Salmão Crocante (10 un)",
                Category: catOriental,
                Desc: "Rolinho empanado e frito recheado com salmão e cream cheese cremoso, finalizado com molho tarê especial e cebolinha.",
                Price: 38.00m, Cost: 12.50m, Highlight: true, Order: 13,
                Image: "https://images.unsplash.com/photo-1617196034796-73dfa7b1fd56?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Salmão Fresco em Filé", 0.12m), ("Arroz Japonês Especial Koshihikari", 0.10m), ("Cream Cheese Gourmet Especial", 0.05m), ("Farinha de Trigo Especial", 0.05m) }
            ),
            (
                Name: "Poke Bowl Salmão Completo Fresh",
                Category: catOriental,
                Desc: "Bowl havaiano com base de arroz japonês temperado, cubos generosos de salmão fresco, avocado, cream cheese e gergelim.",
                Price: 56.00m, Cost: 18.00m, Highlight: true, Order: 14,
                Image: "https://images.unsplash.com/photo-1543339308-43e59d6b73a6?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Salmão Fresco em Filé", 0.15m), ("Arroz Japonês Especial Koshihikari", 0.15m), ("Abacate / Avocado Maduro", 0.08m), ("Cream Cheese Gourmet Especial", 0.04m) }
            ),
            (
                Name: "Yakisoba Tradicional Especial",
                Category: catOriental,
                Desc: "Massa artesanal frita na wok com lâminas de filé mignon, frango, legumes crocantes e molho oriental aromatizado.",
                Price: 46.00m, Cost: 13.50m, Highlight: false, Order: 15,
                Image: "https://images.unsplash.com/photo-1603133872878-684f208fb84b?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Filé Mignon Bovino", 0.08m), ("Peito de Frango Resfriado", 0.08m), ("Farinha de Trigo Especial", 0.12m), ("Cebola Roxa", 0.06m) }
            ),
            (
                Name: "Temaki Salmão Completo",
                Category: catOriental,
                Desc: "Cone crocante de alga nori recheado até a borda com salmão fresco em cubos, cream cheese gourmet e cebolinha picada.",
                Price: 32.00m, Cost: 10.50m, Highlight: true, Order: 16,
                Image: "https://images.unsplash.com/photo-1583623025817-d180a2221d0a?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Salmão Fresco em Filé", 0.10m), ("Arroz Japonês Especial Koshihikari", 0.06m), ("Alga Marinha Nori (pacote 100 folhas)", 0.01m), ("Cream Cheese Gourmet Especial", 0.03m) }
            ),

            // Sobremesas
            (
                Name: "Petit Gâteau com Sorvete Artesanal",
                Category: catSobremesa,
                Desc: "Bolo quente de chocolate belga com recheio cremoso e casca aveludada, acompanhado de sorvete artesanal de baunilha.",
                Price: 32.00m, Cost: 8.90m, Highlight: true, Order: 17,
                Image: "https://images.unsplash.com/photo-1624353365286-3f8d62daad51?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Chocolate Meio Amargo Belga 70%", 0.08m), ("Sorvete Artesanal de Baunilha", 0.10m), ("Farinha de Trigo Especial", 0.04m) }
            ),
            (
                Name: "Cheesecake de Frutas Vermelhas",
                Category: catSobremesa,
                Desc: "Fatia generosa de cheesecake ao estilo nova-iorquino com base crocante e calda artesanal de amoras, morangos e mirtilos.",
                Price: 29.00m, Cost: 7.80m, Highlight: true, Order: 18,
                Image: "https://images.unsplash.com/photo-1533134242443-d4fd215305ad?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Cream Cheese Gourmet Especial", 0.09m), ("Frutas Vermelhas Congeladas", 0.06m), ("Farinha de Trigo Especial", 0.03m) }
            ),
            (
                Name: "Torta Holandesa Clássica",
                Category: catSobremesa,
                Desc: "Creme suave aerado com borda de biscoitos calypso e cobertura ganache brilhante de puro chocolate meio amargo.",
                Price: 26.00m, Cost: 6.90m, Highlight: false, Order: 19,
                Image: "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Chocolate Meio Amargo Belga 70%", 0.06m), ("Leite Integral Pasteurizado", 0.08m), ("Farinha de Trigo Especial", 0.04m) }
            ),
            (
                Name: "Mousse de Chocolate Belga 70%",
                Category: catSobremesa,
                Desc: "Sobremesa aerada e aveludada produzida com cacau nobre belga 70%, raspas de chocolate e toque suave de flor de sal.",
                Price: 24.00m, Cost: 6.20m, Highlight: false, Order: 20,
                Image: "https://images.unsplash.com/photo-1579954115545-a95591f28bfc?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Chocolate Meio Amargo Belga 70%", 0.07m), ("Leite Integral Pasteurizado", 0.05m) }
            ),
            (
                Name: "Banoffee Pie Tradicional",
                Category: catSobremesa,
                Desc: "Massa crocante com camadas fartas de doce de leite artesanal cremoso, rodelas de banana fresca, chantilly leve e canela.",
                Price: 26.00m, Cost: 7.20m, Highlight: true, Order: 21,
                Image: "https://images.unsplash.com/photo-1587314168485-3236d6710814?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Doce de Leite Cremoso Gourmet", 0.08m), ("Banana Prata Fresca", 0.08m), ("Farinha de Trigo Especial", 0.03m) }
            ),

            // Bebidas & Cafeteria
            (
                Name: "Suco Natural de Laranja 500ml",
                Category: catBebidas,
                Desc: "Suco fresco 100% natural espremido na hora com laranjas selecionadas.",
                Price: 12.00m, Cost: 3.20m, Highlight: false, Order: 22,
                Image: "https://images.unsplash.com/photo-1600271886742-f049cd451bba?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Laranja Pera Fresca", 0.50m) }
            ),
            (
                Name: "Suco Especial Maracujá com Hortelã",
                Category: catBebidas,
                Desc: "Suco natural e refrescante da polpa pura de maracujá com folhas frescas de hortelã maceradas e gelo filtrado.",
                Price: 14.00m, Cost: 3.80m, Highlight: false, Order: 23,
                Image: "https://images.unsplash.com/photo-1513558161293-cdaf765ed2fd?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Maracujá Azedo Selecionado", 0.25m) }
            ),
            (
                Name: "Limonada Suíça Cremosa 500ml",
                Category: catBebidas,
                Desc: "Limonada suíça batida com limões tahiti selecionados, leite condensado e gelo cristalino, equilibrada e refrescante.",
                Price: 13.50m, Cost: 3.50m, Highlight: true, Order: 24,
                Image: "https://images.unsplash.com/photo-1523677011781-c91d1bbe2f9e?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Limão Tahiti Fresco", 0.20m), ("Leite Integral Pasteurizado", 0.08m) }
            ),
            (
                Name: "Cerveja Artesanal IPA 500ml",
                Category: catBebidas,
                Desc: "Cerveja artesanal estilo India Pale Ale com aroma cítrico marcante, amargor presente e notas frutadas.",
                Price: 24.00m, Cost: 9.80m, Highlight: true, Order: 25,
                Image: "https://images.unsplash.com/photo-1535958636474-b021ee887b13?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Cerveja Artesanal IPA 500ml", 1.00m) }
            ),
            (
                Name: "Vinho Tinto Cabernet Sauvignon Reserva",
                Category: catBebidas,
                Desc: "Garrafa de vinho fino tinto seco com passagem de 8 meses em carvalho francês, taninos macios e final persistente.",
                Price: 120.00m, Cost: 45.00m, Highlight: true, Order: 26,
                Image: "https://images.unsplash.com/photo-1510812431401-41d2bd2722f3?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Vinho Tinto Cabernet Sauvignon Reserva", 1.00m) }
            ),
            (
                Name: "Café Espresso Duplo Especial",
                Category: catBebidas,
                Desc: "Café espresso encorpado extraído com grãos 100% arábica gourmet de torra média.",
                Price: 8.50m, Cost: 1.80m, Highlight: false, Order: 27,
                Image: "https://images.unsplash.com/photo-1514432324607-a09d9b4aefdd?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Café Gourmet em Grãos", 0.02m) }
            ),
            (
                Name: "Chá Verde Japonês Especial Quente",
                Category: catBebidas,
                Desc: "Autêntico sencha japonês servido em bule de cerâmica, com sabor herbal delicado e propriedades antioxidantes.",
                Price: 9.00m, Cost: 2.00m, Highlight: false, Order: 28,
                Image: "https://images.unsplash.com/photo-1576092768241-dec231879fc3?auto=format&fit=crop&w=600&q=80",
                Ingredients: new[] { ("Chá Verde Japonês Especial", 0.015m) }
            )
        };

        var allProducts = await context.Products.Where(p => p.RestaurantId == restaurant.Id).ToListAsync();
        var allProductsDict = allProducts.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var existingDishesByName = existingDishes.ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);
        var newDishesToSave = new List<Dish>();

        foreach (var def in dishDefinitions)
        {
            if (existingDishesByName.TryGetValue(def.Name, out var dish))
            {
                // Atualiza foto, descrição e categoria se faltar
                dish.UrlImage = def.Image;
                dish.Description = def.Desc;
                dish.Price = def.Price;
                dish.Cost = def.Cost;
                dish.CategoryId = def.Category.Id;
                dish.Highlight = def.Highlight;
                dish.DisplayOrder = def.Order;
                dish.IsActive = true;
            }
            else
            {
                var newDish = new Dish
                {
                    RestaurantId = restaurant.Id,
                    CategoryId = def.Category.Id,
                    Name = def.Name,
                    Description = def.Desc,
                    Price = def.Price,
                    Cost = def.Cost,
                    IsActive = true,
                    Highlight = def.Highlight,
                    DisplayOrder = def.Order,
                    UrlImage = def.Image
                };
                newDishesToSave.Add(newDish);
            }
        }

        if (newDishesToSave.Count > 0)
        {
            await context.Dishes.AddRangeAsync(newDishesToSave);
        }
        await context.SaveChangesAsync();

        // Recarrega todos os pratos após salvar novos
        var allDishes = await context.Dishes.Where(d => d.RestaurantId == restaurant.Id).ToListAsync();
        var allDishesDict = allDishes.ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);

        // Vincula fichas técnicas que estejam ausentes
        var existingDishIngredients = await context.DishIngredients
            .Where(di => allDishes.Select(d => d.Id).Contains(di.DishId))
            .ToListAsync();

        var ingredientsToInsert = new List<DishIngredient>();
        foreach (var def in dishDefinitions)
        {
            if (!allDishesDict.TryGetValue(def.Name, out var dish)) continue;
            foreach (var (productName, quantity) in def.Ingredients)
            {
                if (!allProductsDict.TryGetValue(productName, out var prod)) continue;
                var hasIngredient = existingDishIngredients.Any(i => i.DishId == dish.Id && i.ProductId == prod.Id);
                if (!hasIngredient)
                {
                    ingredientsToInsert.Add(new DishIngredient
                    {
                        DishId = dish.Id,
                        ProductId = prod.Id,
                        Quantity = quantity
                    });
                }
            }
        }
        if (ingredientsToInsert.Count > 0)
        {
            await context.DishIngredients.AddRangeAsync(ingredientsToInsert);
            await context.SaveChangesAsync();
        }

        // Garante que o Cost de cada prato seja calculado a partir dos ingredientes
        var allIngredientsWithProducts = await context.DishIngredients
            .Include(di => di.Product)
            .Where(di => allDishes.Select(d => d.Id).Contains(di.DishId))
            .ToListAsync();

        foreach (var dish in allDishes)
        {
            var ings = allIngredientsWithProducts.Where(di => di.DishId == dish.Id).ToList();
            if (ings.Count > 0)
            {
                var calcCost = decimal.Round(ings.Sum(i => i.Quantity * (i.Product != null ? i.Product.AverageCost : 0m)), 2);
                if (calcCost > 0m)
                {
                    dish.Cost = calcCost;
                    context.Entry(dish).State = EntityState.Modified;
                }
            }
        }
        await context.SaveChangesAsync();

        // 7. Pedidos e Vendas históricas realistas (> 6 meses de histórico operacional: 210 dias)
        var hasOlderOrders = await context.Orders.AnyAsync(o => o.RestaurantId == restaurant.Id && o.CreatedAtUtc <= DateTime.UtcNow.AddDays(-60));
        if (!hasOlderOrders)
        {
            var random = new Random(42);
            var tables = new[]
            {
                "Mesa 01", "Mesa 02", "Mesa 03", "Mesa 04", "Mesa 05", "Mesa 06",
                "Mesa 07", "Mesa 08", "Mesa 09", "Mesa 10", "Mesa 11", "Mesa 12",
                "Balcão 01", "Balcão 02", "Balcão 03", "Balcão 04",
                "Delivery iFood 101", "Delivery iFood 102", "Delivery iFood 103", "Delivery iFood 104", "Delivery iFood 105",
                "Salão VIP 01"
            };

            var paymentMethods = new[]
            {
                PaymentMethod.CreditCard,
                PaymentMethod.DebitCard,
                PaymentMethod.Pix,
                PaymentMethod.Cash
            };

            var ordersToInsert = new List<Order>();
            var now = DateTime.UtcNow;

            // Histórico de 210 dias (~7 meses) para dar volume consistente e permitir análises de inteligência
            for (var daysAgo = 210; daysAgo >= 0; daysAgo--)
            {
                var dayDate = now.AddDays(-daysAgo).Date;
                var dayOfWeek = dayDate.DayOfWeek;
                var isWeekend = dayOfWeek == DayOfWeek.Friday || dayOfWeek == DayOfWeek.Saturday || dayOfWeek == DayOfWeek.Sunday;
                var ordersCountToday = isWeekend ? random.Next(20, 36) : random.Next(10, 18);

                // Se já existirem pedidos criados nesse dia recente, pulamos a duplicação
                var dayStart = dayDate;
                var dayEnd = dayDate.AddDays(1);
                var alreadyHasOrders = await context.Orders.AnyAsync(o => o.RestaurantId == restaurant.Id && o.CreatedAtUtc >= dayStart && o.CreatedAtUtc < dayEnd);
                if (alreadyHasOrders) continue;

                for (var i = 0; i < ordersCountToday; i++)
                {
                    // Distribuição entre almoço (11h45 - 14h30) e jantar (18h30 - 23h00)
                    var isLunch = (i % 2 == 0);
                    var hour = isLunch ? (11 + random.Next(0, 3)) : (18 + random.Next(0, 5));
                    var minute = random.Next(0, 58);
                    var orderCreatedAt = dayDate.AddHours(hour).AddMinutes(minute);

                    var isToday = daysAgo == 0;
                    var isPaid = !isToday || i < ordersCountToday - 3;
                    var status = isPaid ? OrderStatus.Paid : (i == ordersCountToday - 1 ? OrderStatus.Preparing : (i == ordersCountToday - 2 ? OrderStatus.Ready : OrderStatus.Submitted));

                    var order = new Order
                    {
                        RestaurantId = restaurant.Id,
                        RequestId = Guid.NewGuid(),
                        TableReference = tables[random.Next(tables.Length)],
                        Status = status,
                        PaymentMethod = isPaid ? paymentMethods[random.Next(paymentMethods.Length)] : PaymentMethod.Unspecified,
                        CreatedAtUtc = orderCreatedAt,
                        PaidAtUtc = isPaid ? orderCreatedAt.AddMinutes(random.Next(25, 55)) : null,
                        Version = 1,
                        Items = new List<OrderItem>()
                    };

                    var itemsCount = random.Next(1, 4);
                    for (var itemIdx = 0; itemIdx < itemsCount; itemIdx++)
                    {
                        var selectedDish = allDishes[random.Next(allDishes.Count)];
                        var qty = random.Next(1, 3);
                        order.Items.Add(new OrderItem
                        {
                            RestaurantId = restaurant.Id,
                            DishId = selectedDish.Id,
                            DishName = selectedDish.Name,
                            Quantity = qty,
                            UnitPrice = selectedDish.Price,
                            UnitCost = selectedDish.Cost,
                            Observation = "Pedido regular do cliente.",
                            CreatedAtUtc = orderCreatedAt
                        });
                    }

                    ordersToInsert.Add(order);
                }

                // Salva em lotes de 400 pedidos para otimizar memória e inserção no MySQL
                if (ordersToInsert.Count >= 400)
                {
                    await context.Orders.AddRangeAsync(ordersToInsert);
                    await context.SaveChangesAsync();
                    ordersToInsert.Clear();
                }
            }

            if (ordersToInsert.Count > 0)
            {
                await context.Orders.AddRangeAsync(ordersToInsert);
                await context.SaveChangesAsync();
                ordersToInsert.Clear();
            }
        }

        // 8. Financeiro: Contas a Pagar e Receber realistas com mais de 6 meses de histórico
        var hasOlderFinance = await context.FinanceEntries.AnyAsync(f => f.RestaurantId == restaurant.Id && f.CreatedAtUtc <= DateTime.UtcNow.AddDays(-60));
        if (!hasOlderFinance)
        {
            var now = DateTime.UtcNow;
            var financeEntries = new List<FinanceEntry>();

            // Gera os últimos 7 meses completos de contas fixas e fornecedores
            for (var m = 7; m >= 1; m--)
            {
                var monthDate = now.AddMonths(-m);
                var year = monthDate.Year;
                var month = monthDate.Month;

                // Aluguel
                var rentDate = new DateTime(year, month, 10, 10, 0, 0, DateTimeKind.Utc);
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Aluguel Comercial - Rua das Esmeraldas, Marília ({month:D2}/{year})",
                    Category = "Ocupação",
                    Type = FinanceEntryType.Expense,
                    Amount = 4800.00m,
                    DueDate = rentDate,
                    SettledAtUtc = rentDate,
                    CreatedAtUtc = rentDate.AddDays(-10)
                });

                // Folha de Pagamento
                var payrollDate = new DateTime(year, month, 5, 11, 0, 0, DateTimeKind.Utc);
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Folha de Pagamento - Equipe Maki Sushi ({month:D2}/{year})",
                    Category = "Pessoal",
                    Type = FinanceEntryType.Expense,
                    Amount = 14200.00m,
                    DueDate = payrollDate,
                    SettledAtUtc = payrollDate,
                    CreatedAtUtc = payrollDate.AddDays(-5)
                });

                // CPFL Energia
                var cpflDate = new DateTime(year, month, 15, 14, 0, 0, DateTimeKind.Utc);
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"CPFL Paulista - Energia Elétrica ({month:D2}/{year})",
                    Category = "Utilidades",
                    Type = FinanceEntryType.Expense,
                    Amount = 2150.00m + (m * 42.50m),
                    DueDate = cpflDate,
                    SettledAtUtc = cpflDate,
                    CreatedAtUtc = cpflDate.AddDays(-8)
                });

                // Daem Água
                var waterDate = new DateTime(year, month, 18, 9, 0, 0, DateTimeKind.Utc);
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Daem Marília - Água e Saneamento ({month:D2}/{year})",
                    Category = "Utilidades",
                    Type = FinanceEntryType.Expense,
                    Amount = 460.00m + (m * 12.00m),
                    DueDate = waterDate,
                    SettledAtUtc = waterDate,
                    CreatedAtUtc = waterDate.AddDays(-7)
                });

                // Honorários Contabilidade
                var contabDate = new DateTime(year, month, 20, 16, 0, 0, DateTimeKind.Utc);
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Honorários Contábeis - Escritório Marília ({month:D2}/{year})",
                    Category = "Serviços",
                    Type = FinanceEntryType.Expense,
                    Amount = 1200.00m,
                    DueDate = contabDate,
                    SettledAtUtc = contabDate,
                    CreatedAtUtc = contabDate.AddDays(-10)
                });

                // Internet Vivo Fibra
                var netDate = new DateTime(year, month, 22, 10, 0, 0, DateTimeKind.Utc);
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Vivo Fibra Empresas 600Mbps ({month:D2}/{year})",
                    Category = "Utilidades",
                    Type = FinanceEntryType.Expense,
                    Amount = 320.00m,
                    DueDate = netDate,
                    SettledAtUtc = netDate,
                    CreatedAtUtc = netDate.AddDays(-6)
                });

                // Gás Industrial Ultragaz
                var gasDate = new DateTime(year, month, 12, 15, 0, 0, DateTimeKind.Utc);
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Gás GLP Industrial - Ultragaz ({month:D2}/{year})",
                    Category = "Utilidades",
                    Type = FinanceEntryType.Expense,
                    Amount = 1180.00m + (m * 15.00m),
                    DueDate = gasDate,
                    SettledAtUtc = gasDate,
                    CreatedAtUtc = gasDate.AddDays(-5)
                });

                // Manutenção Preventiva
                var maintDate = new DateTime(year, month, 25, 11, 0, 0, DateTimeKind.Utc);
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Manutenção Preventiva Refrigeração ({month:D2}/{year})",
                    Category = "Manutenção",
                    Type = FinanceEntryType.Expense,
                    Amount = 780.00m,
                    DueDate = maintDate,
                    SettledAtUtc = maintDate,
                    CreatedAtUtc = maintDate.AddDays(-4)
                });

                // Compras periódicas de insumos liquidadas (Mar Fresco, Boi Nobre, Hortifruti, etc.)
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Mar Fresco Pescados - Quinzena 1 ({month:D2}/{year})",
                    Category = "Insumos",
                    Type = FinanceEntryType.Expense,
                    Amount = 3650.00m + (m * 45m),
                    DueDate = new DateTime(year, month, 7, 10, 0, 0, DateTimeKind.Utc),
                    SettledAtUtc = new DateTime(year, month, 7, 10, 0, 0, DateTimeKind.Utc),
                    CreatedAtUtc = new DateTime(year, month, 2, 10, 0, 0, DateTimeKind.Utc)
                });

                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Mar Fresco Pescados - Quinzena 2 ({month:D2}/{year})",
                    Category = "Insumos",
                    Type = FinanceEntryType.Expense,
                    Amount = 3890.00m + (m * 30m),
                    DueDate = new DateTime(year, month, 21, 10, 0, 0, DateTimeKind.Utc),
                    SettledAtUtc = new DateTime(year, month, 21, 10, 0, 0, DateTimeKind.Utc),
                    CreatedAtUtc = new DateTime(year, month, 16, 10, 0, 0, DateTimeKind.Utc)
                });

                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Frigorífico Boi Nobre - Cortes Nobres ({month:D2}/{year})",
                    Category = "Insumos",
                    Type = FinanceEntryType.Expense,
                    Amount = 2840.00m + (m * 50m),
                    DueDate = new DateTime(year, month, 14, 11, 0, 0, DateTimeKind.Utc),
                    SettledAtUtc = new DateTime(year, month, 14, 11, 0, 0, DateTimeKind.Utc),
                    CreatedAtUtc = new DateTime(year, month, 9, 11, 0, 0, DateTimeKind.Utc)
                });

                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Hortifruti da Serra - Entrega Mensal ({month:D2}/{year})",
                    Category = "Insumos",
                    Type = FinanceEntryType.Expense,
                    Amount = 1420.00m + (m * 20m),
                    DueDate = new DateTime(year, month, 16, 8, 0, 0, DateTimeKind.Utc),
                    SettledAtUtc = new DateTime(year, month, 16, 8, 0, 0, DateTimeKind.Utc),
                    CreatedAtUtc = new DateTime(year, month, 11, 8, 0, 0, DateTimeKind.Utc)
                });

                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Bebidas Premium Paulista - Bebidas e Vinhos ({month:D2}/{year})",
                    Category = "Insumos",
                    Type = FinanceEntryType.Expense,
                    Amount = 2240.00m + (m * 35m),
                    DueDate = new DateTime(year, month, 19, 15, 0, 0, DateTimeKind.Utc),
                    SettledAtUtc = new DateTime(year, month, 19, 15, 0, 0, DateTimeKind.Utc),
                    CreatedAtUtc = new DateTime(year, month, 14, 15, 0, 0, DateTimeKind.Utc)
                });

                // Receitas Extras (Eventos)
                financeEntries.Add(new FinanceEntry
                {
                    RestaurantId = restaurant.Id,
                    Description = $"Evento Corporativo Fechado ({month:D2}/{year})",
                    Category = "Eventos",
                    Type = FinanceEntryType.Income,
                    Amount = 4200.00m + (m * 120m),
                    DueDate = new DateTime(year, month, 24, 20, 0, 0, DateTimeKind.Utc),
                    SettledAtUtc = new DateTime(year, month, 24, 20, 0, 0, DateTimeKind.Utc),
                    CreatedAtUtc = new DateTime(year, month, 15, 10, 0, 0, DateTimeKind.Utc)
                });
            }

            // Mês corrente e Contas Futuras
            var currentMonth = now.Month;
            var currentYear = now.Year;

            financeEntries.Add(new FinanceEntry
            {
                RestaurantId = restaurant.Id,
                Description = $"Aluguel Comercial - Rua das Esmeraldas ({currentMonth:D2}/{currentYear})",
                Category = "Ocupação",
                Type = FinanceEntryType.Expense,
                Amount = 4800.00m,
                DueDate = now.AddDays(-15),
                SettledAtUtc = now.AddDays(-15),
                CreatedAtUtc = now.AddDays(-25)
            });

            financeEntries.Add(new FinanceEntry
            {
                RestaurantId = restaurant.Id,
                Description = $"Folha de Pagamento - Equipe Maki Sushi ({currentMonth:D2}/{currentYear})",
                Category = "Pessoal",
                Type = FinanceEntryType.Expense,
                Amount = 14200.00m,
                DueDate = now.AddDays(-20),
                SettledAtUtc = now.AddDays(-20),
                CreatedAtUtc = now.AddDays(-28)
            });

            financeEntries.Add(new FinanceEntry
            {
                RestaurantId = restaurant.Id,
                Description = "Fornecedor Mar Fresco Pescados - Quinzena Insumos",
                Category = "Insumos",
                Type = FinanceEntryType.Expense,
                Amount = 3850.00m,
                DueDate = now.AddDays(3),
                SettledAtUtc = null,
                CreatedAtUtc = now
            });

            financeEntries.Add(new FinanceEntry
            {
                RestaurantId = restaurant.Id,
                Description = "Distribuidora Grãos Brasil - Arroz Especial e Nori",
                Category = "Insumos",
                Type = FinanceEntryType.Expense,
                Amount = 1420.00m,
                DueDate = now.AddDays(6),
                SettledAtUtc = null,
                CreatedAtUtc = now
            });

            financeEntries.Add(new FinanceEntry
            {
                RestaurantId = restaurant.Id,
                Description = "EcoPack Embalagens - Caixas Delivery e Sacolas",
                Category = "Embalagens",
                Type = FinanceEntryType.Expense,
                Amount = 890.00m,
                DueDate = now.AddDays(8),
                SettledAtUtc = null,
                CreatedAtUtc = now
            });

            financeEntries.Add(new FinanceEntry
            {
                RestaurantId = restaurant.Id,
                Description = "Reserva Antecipada Evento de Fim de Ano",
                Category = "Eventos",
                Type = FinanceEntryType.Income,
                Amount = 3500.00m,
                DueDate = now.AddDays(10),
                SettledAtUtc = null,
                CreatedAtUtc = now
            });

            await context.FinanceEntries.AddRangeAsync(financeEntries);
            await context.SaveChangesAsync();
        }

        // 9. Histórico operacional de estoque (> 6 meses: 210 dias)
        var hasOlderStock = await context.StockMovements.AnyAsync(m => m.RestaurantId == restaurant.Id && m.CreatedAtUtc <= DateTime.UtcNow.AddDays(-60));
        if (!hasOlderStock)
        {
            var products = await context.Products.Where(p => p.RestaurantId == restaurant.Id && p.IsActive).OrderBy(p => p.Id).ToListAsync();
            var movements = new List<StockMovement>();

            for (var day = 210; day >= 1; day--)
            {
                var date = DateTime.UtcNow.Date.AddDays(-day).AddHours(10);
                foreach (var product in products)
                {
                    var usage = Math.Max(0.1m, Math.Round(product.MinimumQuantity / 45m, 2));
                    movements.Add(new StockMovement
                    {
                        RestaurantId = restaurant.Id,
                        ProductId = product.Id,
                        MovementType = StockMovementType.ManualDecrease,
                        QuantityDelta = -usage,
                        UnitCostSnapshot = product.AverageCost,
                        CreatedAtUtc = date
                    });

                    // Reposição semanal
                    if (day % 7 == 0)
                    {
                        movements.Add(new StockMovement
                        {
                            RestaurantId = restaurant.Id,
                            ProductId = product.Id,
                            MovementType = StockMovementType.Import,
                            QuantityDelta = usage * 6.5m,
                            UnitCostSnapshot = product.AverageCost,
                            CreatedAtUtc = date.AddHours(3)
                        });
                    }
                }

                if (movements.Count >= 500)
                {
                    await context.StockMovements.AddRangeAsync(movements);
                    await context.SaveChangesAsync();
                    movements.Clear();
                }
            }

            if (movements.Count > 0)
            {
                await context.StockMovements.AddRangeAsync(movements);
                await context.SaveChangesAsync();
            }
        }

        // 10. Histórico de preços de compras por fornecedor (últimos 6 meses)
        if (!await context.SupplierProductPriceHistories.AnyAsync(h => h.RestaurantId == restaurant.Id && h.CreatedAtUtc <= DateTime.UtcNow.AddDays(-60)))
        {
            var suppliers = await context.Suppliers.Where(s => s.RestaurantId == restaurant.Id).OrderBy(s => s.Id).ToListAsync();
            var priceHistory = new List<SupplierProductPriceHistory>();
            var products = await context.Products.Where(p => p.RestaurantId == restaurant.Id).ToListAsync();

            for (var m = 6; m >= 0; m--)
            {
                var monthDate = DateTime.UtcNow.AddMonths(-m);
                foreach (var product in products.Take(12))
                {
                    foreach (var supplier in suppliers.Take(4))
                    {
                        var purchaseDate = monthDate.AddDays(supplier.Id * 2 + product.Id % 5);
                        if (purchaseDate > DateTime.UtcNow) continue;

                        priceHistory.Add(new SupplierProductPriceHistory
                        {
                            RestaurantId = restaurant.Id,
                            SupplierId = supplier.Id,
                            SupplierRawName = supplier.Name,
                            ProductRawName = product.Name,
                            Unit = product.Unit,
                            UnitPrice = decimal.Round(product.AverageCost * (0.94m + ((supplier.Id + m) % 6) * 0.02m), 2),
                            QuantityPurchased = 15m + ((supplier.Id * 3 + m * 5) % 30),
                            PurchasedAtUtc = purchaseDate,
                            CreatedAtUtc = purchaseDate
                        });
                    }
                }
            }

            if (priceHistory.Count > 0)
            {
                await context.SupplierProductPriceHistories.AddRangeAsync(priceHistory);
                await context.SaveChangesAsync();
            }
        }
    }

    private static string HashPassword(string password)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        using var pbkdf2 = new Rfc2898DeriveBytes(passwordBytes, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256);
        var hash = pbkdf2.GetBytes(HashSize);

        var bytes = new byte[1 + SaltSize + HashSize];
        bytes[0] = FormatVersion;
        Buffer.BlockCopy(salt, 0, bytes, 1, SaltSize);
        Buffer.BlockCopy(hash, 0, bytes, 1 + SaltSize, HashSize);

        return Convert.ToBase64String(bytes);
    }

    private static async Task<bool> TrySeedFromSqlFileAsync(IsmDbContext context)
    {
        if (!context.Database.IsRelational())
        {
            return false;
        }

        var seedPath = ResolveSeedSqlPath();
        if (seedPath is null)
        {
            return false;
        }

        var sql = await File.ReadAllTextAsync(seedPath, Encoding.UTF8);
        if (string.IsNullOrWhiteSpace(sql))
        {
            return false;
        }

        await context.Database.ExecuteSqlRawAsync(sql);
        return true;
    }

    private static string? ResolveSeedSqlPath()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "ism_seed.sql"),
            Path.Combine(AppContext.BaseDirectory, "database", "seeds", "ism_seed.sql")
        };

        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (var i = 0; i < 6 && dir is not null; i++, dir = dir.Parent)
        {
            candidates.Add(Path.Combine(dir.FullName, "database", "seeds", "ism_seed.sql"));
        }

        return candidates.FirstOrDefault(File.Exists);
    }
}
