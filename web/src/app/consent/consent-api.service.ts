import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ConsentChoices, ConsentDecision } from './consent.models';

export const DOMAIN_ID = 'demo-shop';
const VISITOR_KEY = 'sp_visitor_id';

@Injectable({ providedIn: 'root' })
export class ConsentApiService {
  private readonly http = inject(HttpClient);

  load(): Observable<ConsentDecision> {
    return this.http.get<ConsentDecision>(this.url());
  }

  save(categories: ConsentChoices): Observable<void> {
    return this.http.put<void>(this.url(), { categories });
  }

  private url(): string {
    return `/api/domains/${DOMAIN_ID}/consents/${encodeURIComponent(visitorId())}`;
  }
}

/** Visitor id from ?visitor=... (handy for testing with seeded visitors), otherwise a random id kept in localStorage. */
function visitorId(): string {
  const fromUrl = new URLSearchParams(window.location.search).get('visitor');
  if (fromUrl) {
    return fromUrl;
  }
  let id = localStorage.getItem(VISITOR_KEY);
  if (!id) {
    id = crypto.randomUUID();
    localStorage.setItem(VISITOR_KEY, id);
  }
  return id;
}
