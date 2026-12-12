import { sanitize, executeQuery } from './utils';

export function handleRequest(untrustedVal: string): void {
    const cleanVal = sanitize(untrustedVal);
    if (cleanVal.length > 0) {
        executeQuery(cleanVal);
    }
}
