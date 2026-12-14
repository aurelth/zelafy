import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Notice } from './notice';

@Component({
  imports: [Notice],
  template: `<zf-notice [kind]="kind">Código incorreto.</zf-notice>`,
})
class Host {
  kind: 'error' | 'info' = 'error';
}

describe('Notice', () => {
  const render = async (kind: 'error' | 'info'): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.kind = kind;
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).querySelector('zf-notice')!;
  };

  it('announces an error right away, with the alert icon and the red text', async () => {
    const notice = await render('error');

    expect(notice.getAttribute('role')).toBe('alert');
    expect(notice.className).toContain('text-danger');
    expect(notice.querySelectorAll('path')).toHaveLength(3);
    expect(notice.textContent).toContain('Código incorreto.');
  });

  it('announces an info calmly, on the yellow strip with the check icon', async () => {
    const notice = await render('info');

    expect(notice.getAttribute('role')).toBe('status');
    expect(notice.className).toContain('bg-accent-soft');
    expect(notice.className).toContain('text-on-accent');
    expect(notice.querySelectorAll('path')).toHaveLength(2);
  });
});
