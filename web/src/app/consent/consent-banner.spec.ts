import { TestBed } from '@angular/core/testing';
import { provideMockStore } from '@ngrx/store/testing';
import { ConsentBanner } from './consent-banner';
import { BannerReason, ConsentDecision } from './consent.models';
import { ConsentState, initialState } from './consent.reducer';

const necessaryOnly = { necessary: true, preferences: false, statistics: false, marketing: false };

function render(decision: ConsentDecision): HTMLElement {
  const state: { consent: ConsentState } = {
    consent: { ...initialState, status: 'loaded', decision },
  };
  TestBed.configureTestingModule({
    imports: [ConsentBanner],
    providers: [provideMockStore({ initialState: state })],
  });
  const fixture = TestBed.createComponent(ConsentBanner);
  fixture.detectChanges();
  return fixture.nativeElement;
}

const bannerFor = (reason: BannerReason) =>
  render({ showBanner: true, reason, categories: necessaryOnly });

describe('consent banner', () => {
  it('tells visitors whose consent has expired why they are asked again', () => {
    const heading = bannerFor('consent-expired').querySelector('h2')?.textContent;

    expect(heading).toContain('Your cookie choices have expired');
  });

  it('still explains a policy change', () => {
    const heading = bannerFor('policy-changed').querySelector('h2')?.textContent;

    expect(heading).toContain('Our cookie policy has changed');
  });

  it('lists every category, with necessary always on', () => {
    const banner = bannerFor('no-consent');
    const names = Array.from(banner.querySelectorAll('.name'), (name) => name.textContent);
    const necessary = banner.querySelector<HTMLInputElement>('input');

    expect(names).toEqual(['Necessary', 'Preferences', 'Statistics', 'Marketing']);
    expect(necessary?.checked).toBe(true);
    expect(necessary?.disabled).toBe(true);
  });

  it('stays hidden while consent is current', () => {
    const banner = render({ showBanner: false, reason: 'none', categories: necessaryOnly });

    expect(banner.querySelector('.banner')).toBeNull();
  });
});
