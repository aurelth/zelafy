namespace Zelafy.Marketplace.Infrastructure.Data.Migrations;

/// <summary>
/// O catálogo com que o Zelafy começa (lista aprovada em 2026-12-26) e a passagem dos perfis que já existiam para ele.
/// Só a migration <see cref="AddCatalog"/> usa: depois dela, quem muda o catálogo é o Admin, pelo painel. Os códigos das
/// seis categorias e das seis cidades são os que já valiam quando a lista era fixa no programa.
/// </summary>
internal static class CatalogSeed
{
    public const string Insert = """
        INSERT INTO marketplace.service_categories (code, name, description, icon, is_active, position) VALUES
            ('air-conditioning', 'Ar-condicionado', 'Instalação, limpeza e manutenção do aparelho, com o orçamento combinado antes.', 'air-conditioner', true, 1),
            ('general-repairs', 'Reparos gerais', 'Montagem de móveis, prateleiras, suportes de TV e pequenos reparos pela casa.', 'toolbox', true, 2),
            ('cleaning', 'Limpeza', 'Limpeza residencial, pós-obra e de estofados, com o que está incluso combinado antes.', 'cleaning', true, 3),
            ('electrical', 'Elétrica', 'Tomadas, chuveiros, luminárias e quadro de energia, com segurança.', 'bolt', true, 4),
            ('plumbing', 'Hidráulica', 'Vazamentos, torneiras, registros e desentupimentos, com encanador verificado.', 'faucet', true, 5),
            ('painting', 'Pintura', 'Paredes, tetos e portas, com preparo e acabamento combinados no orçamento.', 'paint-roller', true, 6);

        INSERT INTO marketplace.catalog_services (code, category_code, name, is_active, position) VALUES
            ('air-conditioning-installation', 'air-conditioning', 'Instalação', true, 1),
            ('air-conditioning-cleaning', 'air-conditioning', 'Limpeza', true, 2),
            ('air-conditioning-maintenance', 'air-conditioning', 'Manutenção', true, 3),
            ('general-repairs-furniture-assembly', 'general-repairs', 'Montagem de móveis', true, 1),
            ('general-repairs-shelves-and-mounts', 'general-repairs', 'Prateleiras e suportes', true, 2),
            ('general-repairs-small-repairs', 'general-repairs', 'Pequenos reparos', true, 3),
            ('cleaning-home', 'cleaning', 'Residencial', true, 1),
            ('cleaning-post-construction', 'cleaning', 'Pós-obra', true, 2),
            ('cleaning-upholstery', 'cleaning', 'Estofados', true, 3),
            ('electrical-outlets-and-switches', 'electrical', 'Tomadas e interruptores', true, 1),
            ('electrical-shower', 'electrical', 'Chuveiro', true, 2),
            ('electrical-light-fixtures', 'electrical', 'Luminárias', true, 3),
            ('electrical-panel', 'electrical', 'Quadro de energia', true, 4),
            ('plumbing-leaks', 'plumbing', 'Vazamentos', true, 1),
            ('plumbing-taps-and-valves', 'plumbing', 'Torneiras e registros', true, 2),
            ('plumbing-unclogging', 'plumbing', 'Desentupimentos', true, 3),
            ('painting-walls-and-ceilings', 'painting', 'Paredes e tetos', true, 1),
            ('painting-doors-and-windows', 'painting', 'Portas e janelas', true, 2);

        INSERT INTO marketplace.catalog_questions (id, service_code, position, text, kind, is_required, options) VALUES
            (gen_random_uuid(), 'air-conditioning-installation', 1, 'Qual é a potência do aparelho?', 'One', true, ARRAY['9.000 BTUs', '12.000 BTUs', '18.000 BTUs', '24.000 BTUs ou mais', 'Não sei']::text[]),
            (gen_random_uuid(), 'air-conditioning-installation', 2, 'A tubulação já está pronta?', 'One', true, ARRAY['Sim', 'Não', 'Não sei']::text[]),
            (gen_random_uuid(), 'air-conditioning-installation', 3, 'Quantos aparelhos?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), 'air-conditioning-cleaning', 1, 'Qual é o tipo do aparelho?', 'One', true, ARRAY['Split', 'Janela', 'Cassete', 'Não sei']::text[]),
            (gen_random_uuid(), 'air-conditioning-cleaning', 2, 'Quantos aparelhos?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), 'air-conditioning-maintenance', 1, 'O que está acontecendo?', 'Many', true, ARRAY['Não gela', 'Pinga água', 'Faz barulho', 'Não liga', 'Outro']::text[]),
            (gen_random_uuid(), 'air-conditioning-maintenance', 2, 'Qual é o tipo do aparelho?', 'One', true, ARRAY['Split', 'Janela', 'Cassete', 'Não sei']::text[]),
            (gen_random_uuid(), 'general-repairs-furniture-assembly', 1, 'Quais móveis?', 'Many', true, ARRAY['Guarda-roupa', 'Cama', 'Estante', 'Mesa', 'Outro']::text[]),
            (gen_random_uuid(), 'general-repairs-furniture-assembly', 2, 'Quantos itens?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), 'general-repairs-shelves-and-mounts', 1, 'O que vai fixar?', 'Many', true, ARRAY['Prateleira', 'Suporte de TV', 'Quadro', 'Cortina', 'Outro']::text[]),
            (gen_random_uuid(), 'general-repairs-shelves-and-mounts', 2, 'Como é a parede?', 'One', true, ARRAY['Alvenaria', 'Drywall', 'Não sei']::text[]),
            (gen_random_uuid(), 'general-repairs-small-repairs', 1, 'O que precisa de reparo?', 'Many', true, ARRAY['Porta', 'Fechadura', 'Janela', 'Piso', 'Outro']::text[]),
            (gen_random_uuid(), 'cleaning-home', 1, 'Quantos quartos?', 'One', true, ARRAY['1', '2', '3', '4 ou mais']::text[]),
            (gen_random_uuid(), 'cleaning-home', 2, 'Quantos banheiros?', 'One', true, ARRAY['1', '2', '3 ou mais']::text[]),
            (gen_random_uuid(), 'cleaning-home', 3, 'Com que frequência?', 'One', true, ARRAY['Uma vez', 'Toda semana', 'A cada 15 dias', 'Todo mês']::text[]),
            (gen_random_uuid(), 'cleaning-post-construction', 1, 'Qual é o tamanho do imóvel, em m²?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), 'cleaning-post-construction', 2, 'A obra já terminou?', 'One', true, ARRAY['Sim', 'Ainda não']::text[]),
            (gen_random_uuid(), 'cleaning-upholstery', 1, 'O que vai limpar?', 'Many', true, ARRAY['Sofá', 'Colchão', 'Poltrona', 'Cadeira', 'Tapete']::text[]),
            (gen_random_uuid(), 'cleaning-upholstery', 2, 'Quantas peças?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), 'electrical-outlets-and-switches', 1, 'O que você precisa?', 'One', true, ARRAY['Instalar', 'Trocar', 'Consertar']::text[]),
            (gen_random_uuid(), 'electrical-outlets-and-switches', 2, 'Quantos pontos?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), 'electrical-shower', 1, 'O que você precisa?', 'One', true, ARRAY['Instalar', 'Trocar', 'Consertar']::text[]),
            (gen_random_uuid(), 'electrical-shower', 2, 'Qual é a voltagem?', 'One', true, ARRAY['110 V', '220 V', 'Não sei']::text[]),
            (gen_random_uuid(), 'electrical-light-fixtures', 1, 'Quantas luminárias?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), 'electrical-light-fixtures', 2, 'Qual é a altura do teto?', 'One', true, ARRAY['Até 3 metros', 'Mais de 3 metros', 'Não sei']::text[]),
            (gen_random_uuid(), 'electrical-panel', 1, 'O que está acontecendo?', 'Many', true, ARRAY['Disjuntor caindo', 'Cheiro de queimado', 'Falta de energia', 'Quero ampliar', 'Outro']::text[]),
            (gen_random_uuid(), 'plumbing-leaks', 1, 'Onde está o vazamento?', 'Many', true, ARRAY['Pia', 'Vaso', 'Chuveiro', 'Parede ou teto', 'Não sei']::text[]),
            (gen_random_uuid(), 'plumbing-leaks', 2, 'A água está fechada?', 'One', true, ARRAY['Sim', 'Não', 'Não sei onde fecha']::text[]),
            (gen_random_uuid(), 'plumbing-taps-and-valves', 1, 'O que você precisa?', 'One', true, ARRAY['Instalar', 'Trocar', 'Consertar']::text[]),
            (gen_random_uuid(), 'plumbing-taps-and-valves', 2, 'Quantas peças?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), 'plumbing-unclogging', 1, 'Onde está entupido?', 'Many', true, ARRAY['Pia', 'Vaso', 'Ralo', 'Caixa de gordura', 'Outro']::text[]),
            (gen_random_uuid(), 'painting-walls-and-ceilings', 1, 'Onde vai ser a pintura?', 'One', true, ARRAY['Dentro', 'Fora', 'Dentro e fora']::text[]),
            (gen_random_uuid(), 'painting-walls-and-ceilings', 2, 'Qual é a área, em m²?', 'Number', false, ARRAY[]::text[]),
            (gen_random_uuid(), 'painting-walls-and-ceilings', 3, 'Você já tem a tinta?', 'One', true, ARRAY['Sim', 'Não']::text[]),
            (gen_random_uuid(), 'painting-doors-and-windows', 1, 'Qual é o material?', 'One', true, ARRAY['Madeira', 'Metal', 'Não sei']::text[]),
            (gen_random_uuid(), 'painting-doors-and-windows', 2, 'Quantas peças?', 'Number', true, ARRAY[]::text[]),
            (gen_random_uuid(), NULL, 1, 'Como é o imóvel?', 'One', true, ARRAY['Casa', 'Apartamento', 'Comércio']::text[]);

        INSERT INTO marketplace.served_cities (code, ibge_code, name, state, is_active, position) VALUES
            ('blumenau', 4202404, 'Blumenau', 'SC', true, 1),
            ('florianopolis', 4205407, 'Florianópolis', 'SC', true, 2),
            ('balneario-camboriu', 4202008, 'Balneário Camboriú', 'SC', true, 3),
            ('itapema', 4208302, 'Itapema', 'SC', true, 4),
            ('joinville', 4209102, 'Joinville', 'SC', true, 5),
            ('itajai', 4208203, 'Itajaí', 'SC', true, 6);
        """;

    /// <summary>
    /// Quem já tinha escolhido uma categoria ("elétrica") fica com todos os serviços dela, na ordem do catálogo, e tira
    /// depois o que não faz (decisão aprovada em 2026-12-26). "updated_at" não muda: não foi a pessoa que mexeu.
    /// </summary>
    public const string CategoriesToServices = """
        UPDATE marketplace.professional_profiles AS p
        SET services = COALESCE(
            (SELECT array_agg(s.code::text ORDER BY c.position, s.position)
             FROM marketplace.catalog_services s
             JOIN marketplace.service_categories c ON c.code = s.category_code
             WHERE c.code = ANY (p.services)),
            '{}');
        """;

    /// <summary>A volta: cada perfil fica com as categorias dos serviços que tinha.</summary>
    public const string ServicesToCategories = """
        UPDATE marketplace.professional_profiles AS p
        SET services = COALESCE(
            (SELECT array_agg(c.code::text ORDER BY c.position)
             FROM marketplace.service_categories c
             WHERE EXISTS (
                 SELECT 1 FROM marketplace.catalog_services s
                 WHERE s.category_code = c.code AND s.code = ANY (p.services))),
            '{}');
        """;
}
