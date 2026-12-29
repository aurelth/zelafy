import { formatMoney } from '../../shared/util/money';
import { Hire } from './hire.models';
import { momentText } from './order-texts';
import { OrderStatus } from './order.models';

/** O que o cliente lê quando uma contratação paga foi desfeita: quem desfez e como o dinheiro volta. */
export function refundText(
  hire: Hire,
  order: OrderStatus,
): { readonly title: string; readonly text: string } {
  const { cancelledAt, cancelledBy, method, professional, refundedAt } = hire;
  const amount = formatMoney(hire.amountCents);
  const asked = refundedAt
    ? `Pedimos a devolução em ${momentText(refundedAt)}.`
    : 'Estamos pedindo a devolução agora.';
  const way =
    method === 'pix'
      ? 'O valor volta para a conta que pagou o Pix.'
      : 'O valor aparece como crédito na fatura do cartão, no prazo do banco.';
  // Se o pedido já foi cancelado, não há outra proposta para escolher.
  return cancelledBy === 'professional' && order === 'open'
    ? {
        title: 'O profissional não pode fazer o serviço',
        text: `${professional} cancelou em ${momentText(cancelledAt ?? hire.expiresAt)}, e os ${amount} vão voltar para você. ${asked} ${way} O seu pedido voltou a receber propostas.`,
      }
    : { title: `Os ${amount} vão voltar para você`, text: `${asked} ${way}` };
}
