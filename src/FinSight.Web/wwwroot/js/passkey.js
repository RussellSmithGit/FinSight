// FinSight passkey (WebAuthn / FIDO2) helpers. Bridges the browser
// navigator.credentials API and the Fido2 server endpoints, handling the
// base64url <-> ArrayBuffer conversions the WebAuthn API requires.

function base64UrlToBuffer(value) {
    const padding = '='.repeat((4 - (value.length % 4)) % 4);
    const base64 = (value + padding).replace(/-/g, '+').replace(/_/g, '/');
    const raw = atob(base64);
    const buffer = new Uint8Array(raw.length);
    for (let i = 0; i < raw.length; i++) {
        buffer[i] = raw.charCodeAt(i);
    }
    return buffer.buffer;
}

function bufferToBase64Url(buffer) {
    const bytes = new Uint8Array(buffer);
    let str = '';
    for (let i = 0; i < bytes.length; i++) {
        str += String.fromCharCode(bytes[i]);
    }
    return btoa(str).replace(/\+/g, '-').replace(/\//g, '_').replace(/=/g, '');
}

export function isSupported() {
    return typeof window !== 'undefined'
        && window.PublicKeyCredential !== undefined
        && typeof navigator.credentials?.create === 'function';
}

// Registers a new passkey. `optionsJson` is the CredentialCreateOptions JSON
// returned by the server; resolves to the attestation JSON to post back.
export async function createCredential(optionsJson) {
    const options = JSON.parse(optionsJson);

    options.challenge = base64UrlToBuffer(options.challenge);
    options.user.id = base64UrlToBuffer(options.user.id);
    if (Array.isArray(options.excludeCredentials)) {
        options.excludeCredentials = options.excludeCredentials.map(c => ({
            ...c,
            id: base64UrlToBuffer(c.id)
        }));
    }

    const credential = await navigator.credentials.create({ publicKey: options });
    const response = credential.response;

    return JSON.stringify({
        id: credential.id,
        rawId: bufferToBase64Url(credential.rawId),
        type: credential.type,
        clientExtensionResults: credential.getClientExtensionResults(),
        response: {
            attestationObject: bufferToBase64Url(response.attestationObject),
            clientDataJSON: bufferToBase64Url(response.clientDataJSON),
            transports: typeof response.getTransports === 'function' ? response.getTransports() : []
        }
    });
}

// Performs a usernameless assertion. `optionsJson` is the AssertionOptions JSON
// from the server; resolves to the assertion JSON to post back.
export async function getAssertion(optionsJson) {
    const options = JSON.parse(optionsJson);

    options.challenge = base64UrlToBuffer(options.challenge);
    if (Array.isArray(options.allowCredentials)) {
        options.allowCredentials = options.allowCredentials.map(c => ({
            ...c,
            id: base64UrlToBuffer(c.id)
        }));
    }

    const credential = await navigator.credentials.get({ publicKey: options });
    const response = credential.response;

    return JSON.stringify({
        id: credential.id,
        rawId: bufferToBase64Url(credential.rawId),
        type: credential.type,
        clientExtensionResults: credential.getClientExtensionResults(),
        response: {
            authenticatorData: bufferToBase64Url(response.authenticatorData),
            signature: bufferToBase64Url(response.signature),
            clientDataJSON: bufferToBase64Url(response.clientDataJSON),
            userHandle: response.userHandle ? bufferToBase64Url(response.userHandle) : null
        }
    });
}

// Full registration round-trip: begin -> authenticator -> complete.
// Runs in the browser so the session/auth cookies are carried automatically.
export async function register(name) {
    const beginResp = await fetch('/auth/passkey/register/begin', {
        method: 'POST',
        credentials: 'same-origin'
    });
    if (!beginResp.ok) {
        throw new Error('Could not start passkey registration.');
    }
    const optionsJson = await beginResp.text();
    const attestationJson = await createCredential(optionsJson);

    const url = '/auth/passkey/register/complete' + (name ? ('?name=' + encodeURIComponent(name)) : '');
    const completeResp = await fetch(url, {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json' },
        body: attestationJson
    });
    const result = await completeResp.json().catch(() => ({}));
    if (!completeResp.ok || !result.ok) {
        throw new Error(result.error || 'Passkey registration failed.');
    }
    return true;
}

// Full usernameless sign-in round-trip. Returns the URL to navigate to.
export async function login(returnUrl) {
    const beginResp = await fetch('/auth/passkey/login/begin', {
        method: 'POST',
        credentials: 'same-origin'
    });
    if (!beginResp.ok) {
        throw new Error('Could not start passkey sign-in.');
    }
    const optionsJson = await beginResp.text();
    const assertionJson = await getAssertion(optionsJson);

    const url = '/auth/passkey/login/complete' + (returnUrl ? ('?returnUrl=' + encodeURIComponent(returnUrl)) : '');
    const completeResp = await fetch(url, {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json' },
        body: assertionJson
    });
    const result = await completeResp.json().catch(() => ({}));
    if (!completeResp.ok || !result.ok) {
        throw new Error(result.error || 'Passkey sign-in failed.');
    }
    return result.redirect || '/';
}

