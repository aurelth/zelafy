import { jest } from '@jest/globals';
import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, Router } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { installMatchMedia, MatchMediaController } from '../../../../testing/match-media';
import { apiFailure } from '../../../../testing/auth-fakes';
import { DocumentType } from '../../atender/professional-profile.models';
import {
  ADJUSTMENT_SHORTCUTS,
  CONFERENCE_ITEMS,
  TAB_PARAMS,
  VerificationDesk,
} from './verification-desk';
import { AdminVerificationApi } from './verification.api';
import { QueueItem, VerificationCase, VerificationQueue } from './verification.models';

const ID_A = '11111111-1111-4111-8111-111111111111';
const ID_B = '22222222-2222-4222-8222-222222222222';
const ID_C = '33333333-3333-4333-8333-333333333333';
const TYPES: readonly DocumentType[] = ['id-front', 'id-back', 'selfie', 'proof-of-address'];

const item = (userId: string, shortName: string): QueueItem => ({
  userId,
  shortName,
  services: ['plumbing'],
  cities: ['blumenau'],
  submittedAt: '2026-12-15T17:08:00Z',
  reviewedAt: null,
  photoId: null,
});

const queueOf = (...items: QueueItem[]): VerificationQueue => ({
  counts: { inReview: items.length, approved: 18, needsAdjustment: 2 },
  items,
});

const caseOf = (
  userId: string,
  status: VerificationCase['status'] = 'in-review',
): VerificationCase => ({
  userId,
  status,
  fullName: 'Carlos Dias Martins',
  shortName: 'Carlos D.',
  maskedPhone: '(47) 9****-3318',
  services: ['plumbing'],
  cities: ['blumenau'],
  about: 'Trabalho há 12 anos.',
  note: '',
  submittedAt: '2026-12-15T17:08:00Z',
  reviewedAt: null,
  reviewedBy: null,
  photoId: null,
  documents: TYPES.map((type) => ({
    type,
    fileName: `${type}.jpg`,
    sizeBytes: 2048,
    contentType: 'image/jpeg',
    uploadedAt: '2026-12-15T17:00:00Z',
  })),
});

const failing = <T>(reason: unknown): Promise<T> =>
  jest.fn<() => Promise<T>>().mockRejectedValue(reason)();

function deferred<T>(): {
  promise: Promise<T>;
  resolve: (value: T) => void;
  reject: (reason: unknown) => void;
} {
  let resolve!: (value: T) => void;
  let reject!: (reason: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

const flush = async (): Promise<void> => {
  await new Promise((resolve) => setTimeout(resolve, 0));
  TestBed.tick();
  await new Promise((resolve) => setTimeout(resolve, 0));
  TestBed.tick();
};

describe('VerificationDesk', () => {
  let api: {
    list: jest.Mock<AdminVerificationApi['list']>;
    get: jest.Mock<AdminVerificationApi['get']>;
    document: jest.Mock<AdminVerificationApi['document']>;
    approve: jest.Mock<AdminVerificationApi['approve']>;
    requestAdjustment: jest.Mock<AdminVerificationApi['requestAdjustment']>;
  };
  let params: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let current: Map<string, string>;
  let navigate: jest.Mock<
    (
      commands: unknown[],
      extras: { queryParams: Record<string, string | null>; replaceUrl?: boolean },
    ) => Promise<boolean>
  >;
  let media: MatchMediaController;
  let created: string[];
  let revoked: string[];

  const start = (query: Record<string, string> = {}, wide = false): VerificationDesk => {
    media = installMatchMedia(false, wide);
    current = new Map(Object.entries(query));
    params = new BehaviorSubject(convertToParamMap(Object.fromEntries(current)));
    navigate = jest.fn((_commands, extras) => {
      for (const [key, value] of Object.entries(extras.queryParams)) {
        if (value === null) {
          current.delete(key);
        } else {
          current.set(key, value);
        }
      }
      params.next(convertToParamMap(Object.fromEntries(current)));
      return Promise.resolve(true);
    });
    TestBed.configureTestingModule({
      providers: [
        VerificationDesk,
        { provide: AdminVerificationApi, useValue: api },
        { provide: ActivatedRoute, useValue: { queryParamMap: params.asObservable() } },
        { provide: Router, useValue: { navigate } },
      ],
    });
    return TestBed.inject(VerificationDesk);
  };

  beforeEach(() => {
    api = {
      list: jest
        .fn<AdminVerificationApi['list']>()
        .mockResolvedValue(queueOf(item(ID_A, 'Carlos D.'), item(ID_B, 'Luciano C.'))),
      get: jest
        .fn<AdminVerificationApi['get']>()
        .mockImplementation((id) => Promise.resolve(caseOf(id))),
      document: jest
        .fn<AdminVerificationApi['document']>()
        .mockImplementation(() => Promise.resolve(new Blob(['x']))),
      approve: jest.fn<AdminVerificationApi['approve']>().mockResolvedValue(undefined),
      requestAdjustment: jest
        .fn<AdminVerificationApi['requestAdjustment']>()
        .mockResolvedValue(undefined),
    };
    created = [];
    revoked = [];
    let n = 0;
    URL.createObjectURL = jest.fn(() => {
      const url = `blob:photo-${++n}`;
      created.push(url);
      return url;
    });
    URL.revokeObjectURL = jest.fn((url: string) => {
      revoked.push(url);
    });
  });

  describe('the address', () => {
    it('opens on the queue tab with nothing selected when the address says nothing', async () => {
      const desk = start();
      await flush();

      expect(desk.tab()).toBe('in-review');
      expect(desk.selectedId()).toBeNull();
      expect(api.list).toHaveBeenCalledWith('in-review');
      expect(api.get).not.toHaveBeenCalled();
    });

    it.each([
      ['verificados', 'approved'],
      ['ajuste', 'needs-adjustment'],
      ['fila', 'in-review'],
      ['qualquer-coisa', 'in-review'],
    ])('reads ?aba=%s as the %s tab', async (param, status) => {
      const desk = start({ aba: param });
      await flush();

      expect(desk.tab()).toBe(status);
      expect(api.list).toHaveBeenCalledWith(status);
    });

    it('has one address word for each tab', () => {
      expect(TAB_PARAMS).toEqual({
        'in-review': 'fila',
        approved: 'verificados',
        'needs-adjustment': 'ajuste',
      });
    });

    it('opens the case of ?cadastro= and loads it', async () => {
      const desk = start({ cadastro: ID_B });
      await flush();

      expect(desk.selectedId()).toBe(ID_B);
      expect(api.get).toHaveBeenCalledWith(ID_B);
      expect(desk.casePhase()).toBe('ready');
      expect(desk.caseData()?.userId).toBe(ID_B);
    });

    it.each(['../../auth/me', 'abc', ID_A + '/x', '1111'])(
      'ignores a ?cadastro= that is not an id (%s), so it never reaches a route of the API',
      async (bad) => {
        const desk = start({ cadastro: bad });
        await flush();

        expect(desk.selectedId()).toBeNull();
        expect(api.get).not.toHaveBeenCalled();
      },
    );

    it('moves between tabs by changing the address, dropping the open case', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();

      await desk.selectTab('approved');
      await flush();

      expect(navigate).toHaveBeenLastCalledWith(
        [],
        expect.objectContaining({
          queryParams: { aba: 'verificados', cadastro: null },
          queryParamsHandling: 'merge',
        }),
      );
      expect(desk.tab()).toBe('approved');
      expect(desk.selectedId()).toBeNull();
      expect(api.list).toHaveBeenLastCalledWith('approved');
    });

    it('goes back to the first tab by removing ?aba=', async () => {
      const desk = start({ aba: 'ajuste' });
      await flush();

      await desk.selectTab('in-review');

      expect(navigate).toHaveBeenLastCalledWith(
        [],
        expect.objectContaining({ queryParams: { aba: null, cadastro: null } }),
      );
    });

    it('selects a case, and goes back to the list, by the address', async () => {
      const desk = start();
      await flush();

      await desk.select(ID_B);
      await flush();
      expect(desk.selectedId()).toBe(ID_B);

      await desk.backToList();
      await flush();
      expect(desk.selectedId()).toBeNull();
      expect(desk.casePhase()).toBe('none');
    });
  });

  describe('the queue', () => {
    it('keeps the list and the counts of the three tabs', async () => {
      const desk = start();
      expect(desk.queuePhase()).toBe('loading');
      expect(desk.counts()).toBeNull();
      await flush();

      expect(desk.queuePhase()).toBe('ready');
      expect(desk.items().map((i) => i.shortName)).toEqual(['Carlos D.', 'Luciano C.']);
      expect(desk.counts()).toEqual({ inReview: 2, approved: 18, needsAdjustment: 2 });
    });

    it('says it failed, and tries again on demand', async () => {
      api.list.mockRejectedValueOnce(apiFailure(500, 'http.500'));
      const desk = start();
      await flush();
      expect(desk.queuePhase()).toBe('failed');

      await desk.reloadQueue();

      expect(desk.queuePhase()).toBe('ready');
      expect(desk.items()).toHaveLength(2);
    });

    it('ignores the answer of a tab the person already left', async () => {
      const slow = deferred<VerificationQueue>();
      api.list.mockImplementation((status) =>
        status === 'in-review'
          ? slow.promise
          : Promise.resolve({
              ...queueOf(item(ID_C, 'Joana R.')),
              counts: { inReview: 9, approved: 1, needsAdjustment: 0 },
            }),
      );
      const desk = start();
      await desk.selectTab('approved');
      await flush();

      slow.resolve(queueOf(item(ID_A, 'Carlos D.')));
      await flush();

      expect(desk.items().map((i) => i.shortName)).toEqual(['Joana R.']);
    });

    it('ignores the failure of a queue request the person already left behind', async () => {
      const slow = deferred<VerificationQueue>();
      api.list.mockImplementation((status) =>
        status === 'in-review' ? slow.promise : Promise.resolve(queueOf(item(ID_C, 'Joana R.'))),
      );
      const desk = start();
      await desk.selectTab('approved');
      await flush();

      slow.reject(apiFailure(500, 'http.500'));
      await flush();

      expect(desk.queuePhase()).toBe('ready');
      expect(desk.items().map((i) => i.shortName)).toEqual(['Joana R.']);
    });

    it('renews the clock used for "há 2 dias" every minute', () => {
      jest.useFakeTimers({ now: new Date('2026-12-17T15:00:00Z') });
      try {
        const desk = start();
        const before = desk.now().getTime();

        jest.advanceTimersByTime(60_000);

        expect(desk.now().getTime()).toBeGreaterThan(before);
      } finally {
        jest.useRealTimers();
      }
    });
  });

  describe('on a wide screen', () => {
    it('opens the first case of the tab by itself, replacing the address', async () => {
      const desk = start({}, true);
      await flush();

      expect(navigate).toHaveBeenCalledWith(
        [],
        expect.objectContaining({ queryParams: { cadastro: ID_A }, replaceUrl: true }),
      );
      expect(desk.selectedId()).toBe(ID_A);
      expect(api.get).toHaveBeenCalledWith(ID_A);
    });

    it('does not take the case the person already chose', async () => {
      start({ cadastro: ID_B }, true);
      await flush();

      expect(navigate).not.toHaveBeenCalled();
    });

    it('opens nothing when the tab is empty', async () => {
      api.list.mockResolvedValue(queueOf());
      const desk = start({}, true);
      await flush();

      expect(navigate).not.toHaveBeenCalled();
      expect(desk.selectedId()).toBeNull();
    });

    it('opens the first case when a phone is turned into a wide screen', async () => {
      const desk = start();
      await flush();
      expect(navigate).not.toHaveBeenCalled();

      media.setWide(true);
      await flush();

      expect(desk.selectedId()).toBe(ID_A);
    });

    it('does not open anything on a narrow screen: the list comes first', async () => {
      const desk = start();
      await flush();

      expect(desk.selectedId()).toBeNull();
      expect(desk.isWide()).toBe(false);
    });
  });

  describe('the case and its photos', () => {
    it('loads the four photos as local addresses', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();

      expect(api.document.mock.calls.map((call) => call[1])).toEqual([...TYPES]);
      expect(Object.keys(desk.photos()).sort()).toEqual([...TYPES].sort());
      expect(desk.photos().selfie).toEqual({
        state: 'ready',
        url: expect.stringMatching(/^blob:photo-/),
      });
    });

    it('marks a photo that did not load, and loads it again on demand', async () => {
      api.document.mockImplementation((_id, type) =>
        type === 'selfie' ? failing(apiFailure(500, 'http.500')) : Promise.resolve(new Blob(['x'])),
      );
      const desk = start({ cadastro: ID_A });
      await flush();
      expect(desk.photos().selfie).toEqual({ state: 'failed' });
      expect(desk.photos()['id-front']?.state).toBe('ready');

      api.document.mockResolvedValue(new Blob(['y']));
      desk.retryPhoto('selfie');
      await flush();

      expect(desk.photos().selfie?.state).toBe('ready');
    });

    it('lets go of the local addresses when the person opens another case', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();
      const first = created.slice();
      expect(first).toHaveLength(4);

      await desk.select(ID_B);
      await flush();

      expect(revoked).toEqual(expect.arrayContaining(first));
      expect(created).toHaveLength(8);
    });

    it('lets go of the local addresses when the screen goes away, and when a photo is replaced', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();
      desk.retryPhoto('selfie');
      await flush();
      expect(revoked).toHaveLength(1);

      TestBed.resetTestingModule();

      expect(revoked).toHaveLength(5);
    });

    it('throws away the photos and the case of an answer that came after the person moved on', async () => {
      const slowCase = deferred<VerificationCase>();
      api.get.mockImplementation((id) =>
        id === ID_A ? slowCase.promise : Promise.resolve(caseOf(id)),
      );
      const desk = start({ cadastro: ID_A });
      await desk.select(ID_B);
      await flush();

      slowCase.resolve(caseOf(ID_A));
      await flush();

      expect(desk.caseData()?.userId).toBe(ID_B);
      expect(api.document.mock.calls.every((call) => call[0] === ID_B)).toBe(true);
    });

    it('drops a photo that arrives after the person moved to another case, freeing nothing it never created', async () => {
      const slow = deferred<Blob>();
      api.document.mockImplementation((id, type) =>
        id === ID_A && type === 'selfie' ? slow.promise : Promise.resolve(new Blob(['x'])),
      );
      const desk = start({ cadastro: ID_A });
      await flush();
      await desk.select(ID_B);
      await flush();
      const before = created.length;

      slow.resolve(new Blob(['late']));
      await flush();

      expect(created).toHaveLength(before);
      expect(desk.photos().selfie).toEqual(expect.objectContaining({ state: 'ready' }));
    });

    it('says the case does not exist on a 404, and that it failed on any other error', async () => {
      api.get.mockRejectedValueOnce(apiFailure(404, 'marketplace.verification.not_found'));
      const missing = start({ cadastro: ID_A });
      await flush();
      expect(missing.casePhase()).toBe('missing');
      expect(missing.caseData()).toBeNull();

      TestBed.resetTestingModule();
      api.get.mockRejectedValueOnce(new HttpErrorResponse({ status: 0 }));
      const failed = start({ cadastro: ID_A });
      await flush();
      expect(failed.casePhase()).toBe('failed');

      await failed.reloadCase();
      expect(failed.casePhase()).toBe('ready');
    });

    it('ignores the failure of a case that the person already left', async () => {
      const slow = deferred<VerificationCase>();
      api.get.mockImplementation((id) =>
        id === ID_A ? slow.promise : Promise.resolve(caseOf(id)),
      );
      const desk = start({ cadastro: ID_A });
      await desk.select(ID_B);
      await flush();

      slow.reject(apiFailure(500, 'http.500'));
      await flush();

      expect(desk.casePhase()).toBe('ready');
      expect(desk.caseData()?.userId).toBe(ID_B);
    });

    it('ignores the failure of a photo of a case that the person already left', async () => {
      const slow = deferred<Blob>();
      api.document.mockImplementation((id, type) =>
        id === ID_A && type === 'selfie' ? slow.promise : Promise.resolve(new Blob(['x'])),
      );
      const desk = start({ cadastro: ID_A });
      await flush();
      await desk.select(ID_B);
      await flush();

      slow.reject(apiFailure(500, 'http.500'));
      await flush();

      expect(desk.photos().selfie?.state).toBe('ready');
    });

    it('has nothing to load again when no case is open', async () => {
      const desk = start();
      await flush();

      desk.retryPhoto('selfie');

      expect(api.document).not.toHaveBeenCalled();
    });

    it('enlarges a loaded photo in the window of the page, without reading it again', async () => {
      const open = jest.spyOn(window, 'open').mockReturnValue(null);
      const desk = start({ cadastro: ID_A });
      await flush();
      const reads = api.document.mock.calls.length;

      desk.openPhoto('selfie');

      expect(desk.enlarged()).toBe('selfie');
      expect(open).not.toHaveBeenCalled();
      expect(api.document).toHaveBeenCalledTimes(reads);

      desk.closePhoto();
      expect(desk.enlarged()).toBeNull();
      open.mockRestore();
    });

    it('enlarges nothing for a photo that is not loaded yet', async () => {
      api.document.mockImplementation(() => new Promise<Blob>(() => undefined));
      const desk = start({ cadastro: ID_A });
      await flush();

      desk.openPhoto('selfie');

      expect(desk.enlarged()).toBeNull();
    });

    it('closes the window when another case opens, so nobody sees the photo of the previous one', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();
      desk.openPhoto('selfie');

      await desk.reloadCase();

      expect(desk.enlarged()).toBeNull();
    });
  });

  describe('the conference', () => {
    it('has the four items of the approved boards', () => {
      expect(CONFERENCE_ITEMS).toEqual([
        'O nome do documento confere com o do cadastro',
        'Frente e verso estão legíveis e dentro da validade',
        'O rosto da selfie é o do documento, e o documento aparece junto',
        'O comprovante é recente e está no nome da pessoa',
      ]);
    });

    it('only lets approve with the four items marked', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();
      expect(desk.canApprove()).toBe(false);

      for (const index of [0, 1, 2]) {
        desk.toggleCheck(index);
      }
      expect(desk.checkedCount()).toBe(3);
      expect(desk.canApprove()).toBe(false);
      desk.askApproval();
      expect(desk.confirming()).toBe(false);

      desk.toggleCheck(3);
      expect(desk.canApprove()).toBe(true);
      desk.askApproval();
      expect(desk.confirming()).toBe(true);
    });

    it('lets unmark an item', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();
      desk.toggleCheck(0);
      desk.toggleCheck(0);

      expect(desk.checkedCount()).toBe(0);
    });

    it('starts again from zero in each case', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();
      for (const index of [0, 1, 2, 3]) {
        desk.toggleCheck(index);
      }
      desk.openAdjustment();
      desk.setNote('x');

      await desk.select(ID_B);
      await flush();

      expect(desk.checkedCount()).toBe(0);
      expect(desk.adjusting()).toBe(false);
      expect(desk.note()).toBe('');
    });

    it('does not let approve a case that is not in review, even with the four items marked', async () => {
      api.get.mockResolvedValue(caseOf(ID_A, 'approved'));
      const desk = start({ cadastro: ID_A });
      await flush();
      for (const index of [0, 1, 2, 3]) {
        desk.toggleCheck(index);
      }

      expect(desk.canDecide()).toBe(false);
      expect(desk.canApprove()).toBe(false);
    });
  });

  describe('approving', () => {
    const ready = async (
      query: Record<string, string>,
      wide: boolean,
    ): Promise<VerificationDesk> => {
      const desk = start(query, wide);
      await flush();
      for (const index of [0, 1, 2, 3]) {
        desk.toggleCheck(index);
      }
      desk.askApproval();
      return desk;
    };

    it('approves, warns, refreshes the numbers and moves to the next case on a wide screen', async () => {
      const desk = await ready({ cadastro: ID_A }, true);
      api.list.mockResolvedValue({
        ...queueOf(item(ID_B, 'Luciano C.')),
        counts: { inReview: 1, approved: 19, needsAdjustment: 2 },
      });

      await desk.confirmApproval();
      await flush();

      expect(api.approve).toHaveBeenCalledWith(ID_A);
      expect(desk.notice()).toBe(
        'Cadastro de Carlos D. aprovado. A pessoa vai receber um aviso por SMS.',
      );
      expect(desk.counts()?.approved).toBe(19);
      expect(desk.selectedId()).toBe(ID_B);
      expect(desk.confirming()).toBe(false);
      expect(desk.busy()).toBe(false);
    });

    it('moves to the one that followed the approved case, not to the top of the list', async () => {
      api.list.mockResolvedValue(
        queueOf(item(ID_A, 'Carlos D.'), item(ID_B, 'Luciano C.'), item(ID_C, 'Joana R.')),
      );
      const desk = await ready({ cadastro: ID_B }, true);
      api.list.mockResolvedValue(queueOf(item(ID_A, 'Carlos D.'), item(ID_C, 'Joana R.')));

      await desk.confirmApproval();
      await flush();

      expect(desk.selectedId()).toBe(ID_C);
    });

    it('goes back to the list on a phone', async () => {
      const desk = await ready({ cadastro: ID_A }, false);
      api.list.mockResolvedValue(queueOf(item(ID_B, 'Luciano C.')));

      await desk.confirmApproval();
      await flush();

      expect(desk.selectedId()).toBeNull();
      expect(desk.items().map((i) => i.userId)).toEqual([ID_B]);
    });

    it('takes the one before when the approved case was the last of the list', async () => {
      const desk = await ready({ cadastro: ID_B }, true);
      api.list.mockResolvedValue(queueOf(item(ID_A, 'Carlos D.')));

      await desk.confirmApproval();
      await flush();

      expect(desk.selectedId()).toBe(ID_A);
    });

    it('shows the empty queue when the approved case was the only one', async () => {
      api.list.mockResolvedValue(queueOf(item(ID_A, 'Carlos D.')));
      const desk = await ready({ cadastro: ID_A }, true);
      api.list.mockResolvedValue(queueOf());

      await desk.confirmApproval();
      await flush();

      expect(desk.selectedId()).toBeNull();
      expect(desk.items()).toEqual([]);
      expect(desk.queuePhase()).toBe('ready');
    });

    it('stays on the case, now decided, when it was opened from another tab', async () => {
      const desk = await ready({ aba: 'verificados', cadastro: ID_A }, false);
      api.get.mockResolvedValue({
        ...caseOf(ID_A, 'approved'),
        reviewedAt: '2026-12-17T15:00:00Z',
        reviewedBy: 'Aurel T.',
      });

      await desk.confirmApproval();
      await flush();

      expect(desk.selectedId()).toBe(ID_A);
      expect(desk.caseData()?.status).toBe('approved');
    });

    it('reads the case again when it is not in the list of its tab (a link to it, for instance)', async () => {
      api.list.mockResolvedValue(queueOf(item(ID_B, 'Luciano C.')));
      const desk = await ready({ cadastro: ID_A }, true);
      api.get.mockResolvedValue({ ...caseOf(ID_A, 'approved'), reviewedBy: 'Aurel T.' });

      await desk.confirmApproval();
      await flush();

      expect(desk.selectedId()).toBe(ID_A);
      expect(desk.caseData()?.status).toBe('approved');
    });

    it('keeps the list it has when the silent reading after a decision fails', async () => {
      const desk = await ready({ cadastro: ID_A }, false);
      api.list.mockRejectedValue(apiFailure(500, 'http.500'));

      await desk.confirmApproval();
      await flush();

      expect(desk.queuePhase()).toBe('ready');
      expect(desk.notice()).toBe(
        'Cadastro de Carlos D. aprovado. A pessoa vai receber um aviso por SMS.',
      );
    });

    it('does not approve twice when the button is pressed again while the first call runs', async () => {
      const slow = deferred<undefined>();
      const desk = await ready({ cadastro: ID_A }, false);
      api.approve.mockReturnValue(slow.promise);

      const first = desk.confirmApproval();
      await desk.confirmApproval();
      expect(desk.busy()).toBe(true);
      slow.resolve(undefined);
      await first;

      expect(api.approve).toHaveBeenCalledTimes(1);
    });

    it('does not approve without the four items marked, even if asked straight', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();

      await desk.confirmApproval();

      expect(api.approve).not.toHaveBeenCalled();
    });

    it('can step back from the confirmation', async () => {
      const desk = await ready({ cadastro: ID_A }, false);
      expect(desk.confirming()).toBe(true);

      desk.cancelApproval();

      expect(desk.confirming()).toBe(false);
      expect(api.approve).not.toHaveBeenCalled();
    });

    it('says another person decided first, and shows what was decided', async () => {
      const desk = await ready({ cadastro: ID_A }, false);
      api.approve.mockRejectedValue(apiFailure(409, 'marketplace.verification.not_in_review'));
      api.get.mockResolvedValue({ ...caseOf(ID_A, 'needs-adjustment'), note: 'Foto cortada.' });
      api.list.mockResolvedValue(queueOf(item(ID_B, 'Luciano C.')));

      await desk.confirmApproval();
      await flush();

      expect(desk.notice()).toBe(
        'Este cadastro já foi decidido por outra pessoa da equipe. A tela foi atualizada.',
      );
      expect(desk.confirming()).toBe(false);
      expect(desk.caseData()?.status).toBe('needs-adjustment');
      expect(desk.items().map((i) => i.userId)).toEqual([ID_B]);
    });

    it('keeps the window open and says it when the Admin tries to decide their own profile', async () => {
      const desk = await ready({ cadastro: ID_A }, false);
      api.approve.mockRejectedValue(apiFailure(403, 'marketplace.verification.own_profile'));

      await desk.confirmApproval();

      expect(desk.decisionError()).toBe('Você não pode decidir sobre o seu próprio cadastro.');
      expect(desk.confirming()).toBe(true);
      expect(desk.busy()).toBe(false);
    });

    it.each([
      [
        new HttpErrorResponse({ status: 0 }),
        'Não deu para enviar agora. Confira a conexão e tente de novo.',
      ],
      [
        apiFailure(500, 'http.500'),
        'Não deu para enviar agora. Confira a conexão e tente de novo.',
      ],
      [apiFailure(404, 'marketplace.verification.not_found'), 'Não encontramos esse cadastro.'],
    ])('says what went wrong for %#', async (error, text) => {
      const desk = await ready({ cadastro: ID_A }, false);
      api.approve.mockRejectedValue(error);

      await desk.confirmApproval();

      expect(desk.decisionError()).toBe(text);
      expect(desk.confirming()).toBe(true);
    });
  });

  describe('asking for an adjustment', () => {
    const open = async (wide = false, id = ID_A): Promise<VerificationDesk> => {
      const desk = start({ cadastro: id }, wide);
      await flush();
      desk.openAdjustment();
      return desk;
    };

    it('needs no item of the conference, only the reason', async () => {
      const desk = await open();
      desk.setNote('  A selfie ficou escura.  ');

      await desk.sendAdjustment();
      await flush();

      expect(api.requestAdjustment).toHaveBeenCalledWith(ID_A, 'A selfie ficou escura.');
      expect(desk.notice()).toBe(
        'Pedido de ajuste enviado para Carlos D. A pessoa vai receber um aviso por SMS.',
      );
      expect(desk.adjusting()).toBe(false);
    });

    it('ends the warning with one period, also for a short name that has none', async () => {
      api.get.mockResolvedValue({ ...caseOf(ID_A), shortName: 'Madonna' });
      const desk = await open();
      desk.setNote('Foto cortada.');

      await desk.sendAdjustment();
      await flush();

      expect(desk.notice()).toBe(
        'Pedido de ajuste enviado para Madonna. A pessoa vai receber um aviso por SMS.',
      );
    });

    it('moves to the next case of the queue, like an approval', async () => {
      const desk = await open(true);
      api.list.mockResolvedValue(queueOf(item(ID_B, 'Luciano C.')));
      desk.setNote('Foto cortada.');

      await desk.sendAdjustment();
      await flush();

      expect(desk.selectedId()).toBe(ID_B);
    });

    it('moves to the one that followed the case that got the adjustment, not to the top of the list', async () => {
      api.list.mockResolvedValue(
        queueOf(item(ID_A, 'Carlos D.'), item(ID_B, 'Luciano C.'), item(ID_C, 'Joana R.')),
      );
      const desk = await open(true, ID_B);
      api.list.mockResolvedValue(queueOf(item(ID_A, 'Carlos D.'), item(ID_C, 'Joana R.')));
      desk.setNote('Foto cortada.');

      await desk.sendAdjustment();
      await flush();

      expect(desk.selectedId()).toBe(ID_C);
    });

    it.each(['', '   ', '\n\t'])('asks for the reason when it is empty (%j)', async (text) => {
      const desk = await open();
      desk.setNote(text);

      await desk.sendAdjustment();

      expect(desk.noteError()).toBe('Escreva o motivo do ajuste.');
      expect(api.requestAdjustment).not.toHaveBeenCalled();
    });

    it('refuses a reason longer than 300 characters, and takes exactly 300', async () => {
      const desk = await open();
      desk.setNote('a'.repeat(301));
      await desk.sendAdjustment();
      expect(desk.noteError()).toBe('O motivo tem no máximo 300 caracteres.');
      expect(api.requestAdjustment).not.toHaveBeenCalled();

      desk.setNote('a'.repeat(300));
      await desk.sendAdjustment();
      expect(api.requestAdjustment).toHaveBeenCalledTimes(1);
    });

    it('clears the error as soon as the person types', async () => {
      const desk = await open();
      await desk.sendAdjustment();
      expect(desk.noteError()).not.toBeNull();

      desk.setNote('F');

      expect(desk.noteError()).toBeNull();
    });

    it('writes the sentence of each shortcut, one after the other, with a space between', async () => {
      const desk = await open();

      desk.addShortcut(0);
      expect(desk.note()).toBe(ADJUSTMENT_SHORTCUTS[0].text);
      desk.addShortcut(1);
      expect(desk.note()).toBe(`${ADJUSTMENT_SHORTCUTS[0].text} ${ADJUSTMENT_SHORTCUTS[1].text}`);
    });

    it('does not write a shortcut that would pass the 300 characters, and says why', async () => {
      const desk = await open();
      desk.setNote('a'.repeat(250));

      desk.addShortcut(0);

      expect(desk.note()).toBe('a'.repeat(250));
      expect(desk.noteError()).toBe('Não cabe: o motivo tem no máximo 300 caracteres.');
    });

    it('has four shortcuts with the labels of the boards, every sentence within the limit', () => {
      expect(ADJUSTMENT_SHORTCUTS.map((s) => s.label)).toEqual([
        'Foto desfocada',
        'Documento cortado',
        'Selfie sem o documento',
        'Comprovante antigo',
      ]);
      expect(ADJUSTMENT_SHORTCUTS.every((s) => s.text.length <= 150)).toBe(true);
    });

    it('shows the message of the API when it refuses the text, and keeps the panel open', async () => {
      const desk = await open();
      desk.setNote('Foto cortada.');
      api.requestAdjustment.mockRejectedValue(
        apiFailure(400, 'marketplace.verification.note_invalid'),
      );

      await desk.sendAdjustment();

      expect(desk.noteError()).toBe('Escreva o motivo, com até 300 caracteres, só com texto.');
      expect(desk.adjusting()).toBe(true);
    });

    it('says another person decided first', async () => {
      const desk = await open();
      desk.setNote('Foto cortada.');
      api.requestAdjustment.mockRejectedValue(
        apiFailure(409, 'marketplace.verification.not_in_review'),
      );

      await desk.sendAdjustment();
      await flush();

      expect(desk.notice()).toBe(
        'Este cadastro já foi decidido por outra pessoa da equipe. A tela foi atualizada.',
      );
      expect(desk.adjusting()).toBe(false);
    });

    it('says a generic failure inside the panel', async () => {
      const desk = await open();
      desk.setNote('Foto cortada.');
      api.requestAdjustment.mockRejectedValue(new HttpErrorResponse({ status: 0 }));

      await desk.sendAdjustment();

      expect(desk.decisionError()).toBe(
        'Não deu para enviar agora. Confira a conexão e tente de novo.',
      );
      expect(desk.adjusting()).toBe(true);
    });

    it('closes the panel and forgets the text and the errors on Cancel', async () => {
      const desk = await open();
      desk.setNote('Foto cortada.');
      await desk.sendAdjustment().catch(() => undefined);
      desk.closeAdjustment();

      expect(desk.adjusting()).toBe(false);
      expect(desk.note()).toBe('');
      expect(desk.noteError()).toBeNull();
      expect(desk.decisionError()).toBeNull();
    });

    it('does nothing without an open case', async () => {
      const desk = start();
      await flush();
      desk.setNote('x');

      await desk.sendAdjustment();

      expect(api.requestAdjustment).not.toHaveBeenCalled();
    });

    it('forgets the warning when the person picks another tab or case', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();
      desk.setNote('Foto cortada.');
      await desk.sendAdjustment();
      await flush();
      expect(desk.notice()).not.toBeNull();

      await desk.select(ID_C);
      expect(desk.notice()).toBeNull();
    });

    it('forgets the warning when the person picks another tab', async () => {
      const desk = start({ cadastro: ID_A });
      await flush();
      desk.setNote('Foto cortada.');
      await desk.sendAdjustment();
      await flush();

      await desk.selectTab('approved');

      expect(desk.notice()).toBeNull();
    });
  });
});
