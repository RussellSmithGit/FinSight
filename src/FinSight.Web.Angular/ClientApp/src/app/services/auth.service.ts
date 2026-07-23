import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class AuthService {
  async isLoggedIn(): Promise<boolean> {
    try {
      const response = await fetch('/auth/ping', {
        method: 'GET',
        credentials: 'same-origin'
      });
      return response.ok;
    } catch {
      return false;
    }
  }
}
