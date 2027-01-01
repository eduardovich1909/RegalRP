/** Wait for the existing CEF timer without changing its scheduling semantics. */
export const wait = (time: number): Promise<void> => new Promise(resolve => setTimeout(resolve, time));
