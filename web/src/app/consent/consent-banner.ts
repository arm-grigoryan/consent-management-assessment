import { Component, computed, effect, inject, signal } from '@angular/core';
import { Store } from '@ngrx/store';
import { ConsentActions } from './consent.actions';
import { CONSENT_CATEGORIES, ConsentCategory, ConsentChoices } from './consent.models';
import { selectBannerReason, selectDecision, selectSaving, selectShowBanner } from './consent.selectors';

const CATEGORY_TEXT: Record<ConsentCategory, { label: string; description: string }> = {
  necessary: { label: 'Necessary', description: 'Needed for the site to work. Always on.' },
  preferences: { label: 'Preferences', description: 'Remember settings such as your language.' },
  statistics: { label: 'Statistics', description: 'Help us understand how the site is used.' },
  marketing: { label: 'Marketing', description: 'Used to show you relevant ads.' },
};

@Component({
  selector: 'app-consent-banner',
  templateUrl: './consent-banner.html',
  styleUrl: './consent-banner.scss',
})
export class ConsentBanner {
  private readonly store = inject(Store);

  protected readonly visible = this.store.selectSignal(selectShowBanner);
  protected readonly saving = this.store.selectSignal(selectSaving);
  private readonly reason = this.store.selectSignal(selectBannerReason);
  private readonly decision = this.store.selectSignal(selectDecision);

  protected readonly categories = CONSENT_CATEGORIES.map((id) => ({ id, ...CATEGORY_TEXT[id] }));
  protected readonly choices = signal<ConsentChoices>(allSetTo(false));

  protected readonly heading = computed(() => {
    switch (this.reason()) {
      case 'policy-changed':
        return 'Our cookie policy has changed';
      case 'consent-expired':
        return 'Your cookie choices have expired';
      default:
        return 'We use cookies';
    }
  });

  constructor() {
    // Start the toggles from whatever the visitor chose last time.
    effect(() => {
      const decision = this.decision();
      if (decision) {
        this.choices.set({ ...decision.categories });
      }
    });
  }

  protected toggle(category: ConsentCategory, checked: boolean): void {
    this.choices.update((current) => ({ ...current, [category]: checked }));
  }

  protected acceptAll(): void {
    this.save(allSetTo(true));
  }

  protected rejectAll(): void {
    this.save(allSetTo(false));
  }

  protected saveChoices(): void {
    this.save(this.choices());
  }

  private save(categories: ConsentChoices): void {
    this.store.dispatch(ConsentActions.save({ categories: { ...categories, necessary: true } }));
  }
}

function allSetTo(value: boolean): ConsentChoices {
  return { necessary: true, preferences: value, statistics: value, marketing: value };
}
