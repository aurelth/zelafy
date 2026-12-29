import { ChangeDetectionStrategy, Component } from '@angular/core';

/** A caixa tracejada que só existe com o pagamento de mentira: diz que nada é cobrado e deixa escolher o que o banco responde. */
@Component({
  selector: 'zf-test-box',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'note',
    'aria-label': 'Pagamento de teste',
    class:
      'border-field-line text-ink-muted flex flex-col gap-2.5 rounded-[14px] border-[1.5px] border-dashed px-4 py-3.5 text-[13px] leading-[1.4]',
  },
  template: '<ng-content />',
})
export class TestBox {}
