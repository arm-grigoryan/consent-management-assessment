import { firstValueFrom, of } from 'rxjs';
import { ConsentActions } from './consent.actions';
import { ConsentApiService } from './consent-api.service';
import { saveConsent } from './consent.effects';

describe('consent effects', () => {
  it('saves the categories that were switched off as well as the granted ones', async () => {
    const save = vi.fn(() => of(undefined));
    const api: Partial<ConsentApiService> = { save };
    const categories = { necessary: true, preferences: true, statistics: true, marketing: false };
    const actions$ = of(ConsentActions.save({ categories }));

    const result = await firstValueFrom(saveConsent(actions$, api as ConsentApiService));

    expect(save).toHaveBeenCalledWith(categories);
    expect(result).toEqual(ConsentActions.saveSuccess({ categories }));
  });
});
