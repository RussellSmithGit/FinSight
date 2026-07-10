// FinSight PDF delivery helpers. Receives a .NET stream reference, builds a Blob,
// and either downloads it or opens it in a new tab — no browser print dialog involved.

async function toBlobUrl(streamRef) {
    const buffer = await streamRef.arrayBuffer();
    const blob = new Blob([buffer], { type: 'application/pdf' });
    return URL.createObjectURL(blob);
}

export async function downloadFromStream(fileName, streamRef) {
    const url = await toBlobUrl(streamRef);
    const a = document.createElement('a');
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    setTimeout(() => URL.revokeObjectURL(url), 10000);
}

export async function openFromStream(streamRef) {
    const url = await toBlobUrl(streamRef);
    window.open(url, '_blank');
    setTimeout(() => URL.revokeObjectURL(url), 60000);
}
