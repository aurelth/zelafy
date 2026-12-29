using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>Os erros do módulo, com códigos estáveis: o front-end decide pelo código, nunca pelo texto.</summary>
public static class MarketplaceErrors
{
    public static readonly Error InvalidServices =
        Error.Validation("marketplace.services.invalid", "Escolha pelo menos um dos serviços da lista.");

    public static readonly Error InvalidCities =
        Error.Validation("marketplace.cities.invalid", "Escolha pelo menos uma das cidades da lista.");

    public static readonly Error InvalidAbout =
        Error.Validation("marketplace.about.invalid", "Escreva até 300 caracteres, só com texto.");

    public static readonly Error InvalidDocumentType =
        Error.Validation("marketplace.document.type_invalid", "Esse documento não está na lista.");

    public static readonly Error DocumentFormatInvalid =
        Error.Validation("marketplace.document.format_invalid", "Envie uma foto em JPG ou PNG.");

    public static readonly Error DocumentTooLarge =
        Error.Validation("marketplace.document.too_large", "A foto passa de 10 MB. Envie uma menor.");

    public static readonly Error DocumentsMissing =
        Error.Validation("marketplace.verification.documents_missing", "Envie os quatro documentos para mandar para análise.");

    public static readonly Error InvalidReviewNote =
        Error.Validation("marketplace.verification.note_invalid", "Escreva o motivo, com até 300 caracteres, só com texto.");

    public static readonly Error VerificationLocked =
        Error.Conflict("marketplace.verification.locked", "Os documentos não podem ser trocados agora: estão em análise ou já foram aprovados.");

    public static readonly Error VerificationNotInReview =
        Error.Conflict("marketplace.verification.not_in_review", "Só dá para decidir sobre documentos que estão em análise.");

    public static readonly Error CannotReviewOwnProfile =
        Error.Forbidden("marketplace.verification.own_profile", "Você não pode decidir sobre o seu próprio cadastro.");

    public static readonly Error InvalidVerificationStatus =
        Error.Validation("marketplace.verification.status_invalid", "Escolha um dos estados da lista: na fila, verificados ou com ajuste.");

    public static readonly Error VerificationNotFound =
        Error.NotFound("marketplace.verification.not_found", "Não encontramos esse cadastro.");

    public static readonly Error DocumentUnavailable =
        Error.NotFound("marketplace.verification.document_unavailable", "A foto não está disponível agora.");

    public static readonly Error ProfessionalProfileNotFound =
        Error.NotFound("marketplace.professional_profile.not_found", "O perfil de profissional ainda não foi preenchido.");

    public static readonly Error InvalidCategoryName =
        Error.Validation("marketplace.category.name_invalid", "Escreva o nome da categoria, com 2 a 60 letras.");

    public static readonly Error InvalidCategoryDescription =
        Error.Validation("marketplace.category.description_invalid", "Escreva a descrição curta, com até 140 letras.");

    public static readonly Error InvalidCategoryIcon =
        Error.Validation("marketplace.category.icon_invalid", "Escolha um dos ícones da lista.");

    public static readonly Error InvalidCategoryPosition =
        Error.Validation("marketplace.category.position_invalid", "Essa posição não existe na lista de categorias.");

    public static readonly Error CategoryNameTaken =
        Error.Conflict("marketplace.category.name_taken", "Já existe uma categoria com esse nome.");

    public static readonly Error CategoryNotFound =
        Error.NotFound("marketplace.category.not_found", "Não encontramos essa categoria.");

    public static readonly Error CategoryNeedsActiveService =
        Error.Conflict("marketplace.category.needs_active_service", "Para ligar a categoria, ligue antes um serviço dentro dela.");

    public static readonly Error InvalidServiceName =
        Error.Validation("marketplace.service.name_invalid", "Escreva o nome do serviço, com 2 a 60 letras.");

    public static readonly Error ServiceNameTaken =
        Error.Conflict("marketplace.service.name_taken", "Já existe um serviço com esse nome nesta categoria.");

    public static readonly Error ServiceNotFound =
        Error.NotFound("marketplace.service.not_found", "Não encontramos esse serviço.");

    public static readonly Error InvalidQuestions =
        Error.Validation("marketplace.questions.invalid", "Confira as perguntas: cada uma precisa de um texto, e as de escolha, de 2 a 12 opções diferentes.");

    public static readonly Error InvalidMunicipality =
        Error.Validation("marketplace.city.municipality_invalid", "Escolha uma cidade da lista do IBGE.");

    public static readonly Error CityAlreadyServed =
        Error.Conflict("marketplace.city.already_added", "Essa cidade já está na lista.");

    public static readonly Error CityNotFound =
        Error.NotFound("marketplace.city.not_found", "Não encontramos essa cidade.");

    public static readonly Error InvalidPostalCode =
        Error.Validation("marketplace.postal_code.invalid", "Digite o CEP com 8 números.");

    public static readonly Error PostalCodeNotFound =
        Error.NotFound("marketplace.postal_code.not_found", "Não achamos esse CEP. Confira os números.");

    public static readonly Error PostalCodeUnavailable =
        Error.Unavailable("marketplace.postal_code.unavailable", "Não deu para conferir o CEP agora. Tente de novo em instantes.");

    public static readonly Error CityAlreadyOpen =
        Error.Conflict("marketplace.waiting_list.city_open", "O Zelafy já atende essa cidade.");

    public static readonly Error OrderServiceUnavailable =
        Error.Conflict("marketplace.order.service_unavailable", "Esse serviço não está disponível agora. Escolha outro.");

    public static readonly Error InvalidOrderAnswers =
        Error.Validation("marketplace.order.answers_invalid", "Confira as respostas sobre o serviço.");

    public static readonly Error InvalidOrderAddress =
        Error.Validation("marketplace.order.address_invalid", "Confira o endereço: a rua, o bairro e o número.");

    public static readonly Error OrderCityNotServed =
        Error.Conflict("marketplace.order.city_not_served", "Ainda não atendemos essa cidade.");

    public static readonly Error InvalidOrderDescription =
        Error.Validation("marketplace.order.description_invalid", "Conte o que você precisa, com 10 a 500 letras.");

    public static readonly Error InvalidOrderSchedule =
        Error.Validation("marketplace.order.schedule_invalid", "Escolha quando: um dia de hoje até 90 dias, e o período.");

    public static readonly Error InvalidOrderPhotos =
        Error.Validation("marketplace.order.photos_invalid", "Confira as fotos: até 5, em JPG ou PNG.");

    public static readonly Error TooManyOpenOrders =
        Error.Conflict("marketplace.order.too_many_open", "Você já tem 10 pedidos abertos. Cancele um para fazer outro.");

    public static readonly Error OrderNotFound =
        Error.NotFound("marketplace.order.not_found", "Não encontramos esse pedido.");

    public static readonly Error OrderPhotoUnavailable =
        Error.NotFound("marketplace.order.photo_unavailable", "A foto não está disponível agora.");

    public static readonly Error OrderHasContact =
        Error.Validation("marketplace.order.contact", "Tire telefone, e-mail ou link. O contato é liberado depois do pagamento.");

    public static readonly Error ProfessionalNotVerified =
        Error.Forbidden("marketplace.professional.not_verified", "Os pedidos aparecem depois que o seu cadastro for aprovado.");

    public static readonly Error OrderClosedToProposals =
        Error.Conflict("marketplace.proposal.order_closed", "Este pedido não recebe mais propostas.");

    public static readonly Error ProposalAlreadySent =
        Error.Conflict("marketplace.proposal.already_sent", "Você já enviou uma proposta para este pedido.");

    public static readonly Error InvalidProposalPrice =
        Error.Validation("marketplace.proposal.price_invalid", "Digite o valor, a partir de R$ 10,00.");

    public static readonly Error InvalidProposalMaterial =
        Error.Validation("marketplace.proposal.material_invalid", "Diga se o valor inclui o material.");

    public static readonly Error InvalidProposalDetails =
        Error.Validation("marketplace.proposal.details_invalid", "Conte o que está incluso, com 10 a 500 letras.");

    public static readonly Error ProposalHasContact =
        Error.Validation("marketplace.proposal.contact", "Tire telefone, e-mail ou link. O contato é liberado depois do pagamento.");

    public static readonly Error InvalidProposalSchedule =
        Error.Validation("marketplace.proposal.schedule_invalid", "Escolha quando você pode fazer: um dia de hoje até 90 dias, e o período.");

    public static readonly Error ProposalNotFound =
        Error.NotFound("marketplace.proposal.not_found", "Não encontramos essa proposta.");

    public static readonly Error OrderHired =
        Error.Conflict("marketplace.order.hired", "Este pedido já tem um profissional contratado.");

    public static readonly Error ProposalHired =
        Error.Conflict("marketplace.proposal.hired", "O cliente contratou esta proposta. Se não puder fazer, cancele o serviço.");

    public static readonly Error ProposalBeingPaid =
        Error.Conflict("marketplace.proposal.being_paid", "O cliente está pagando esta proposta agora. Tente de novo em alguns minutos.");

    public static readonly Error HiringUnavailable =
        Error.Unavailable("marketplace.hire.unavailable", "O pagamento não está disponível agora. Tente de novo em instantes.");

    public static readonly Error InvalidPayerCpf =
        Error.Validation("marketplace.hire.cpf_invalid", "Confira o CPF de quem paga.");

    public static readonly Error InvalidPayerEmail =
        Error.Validation("marketplace.hire.email_invalid", "Confira o e-mail para o comprovante.");

    public static readonly Error InvalidPaymentMethod =
        Error.Validation("marketplace.hire.method_invalid", "Escolha como pagar: Pix ou cartão.");

    public static readonly Error HireNotFound =
        Error.NotFound("marketplace.hire.not_found", "Não encontramos essa contratação.");

    public static readonly Error TooLateToCancelHire =
        Error.Conflict("marketplace.hire.too_late", "Faltam menos de 24 horas para o serviço. Fale com o suporte.");
}
