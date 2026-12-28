// Keyboard activation for existing styled game controls with role="button".
// Consume both events before activating on release: a click may remove the
// control, and the game bridge's global keyup must not fire a second action.
const pressed = new WeakMap();
function activation(event) {
    if (!event || event.target !== event.currentTarget || event.isComposing) return null;
    if (event.key === 'Enter') return 'Enter';
    if (event.key === ' ' || event.key === 'Spacebar') return 'Space';
    return null;
}
function consume(event) {
    event.preventDefault();
    event.stopPropagation();
}
function enabled(target) {
    return target && !target.disabled && target.getAttribute?.('aria-disabled') !== 'true';
}
export function buttonKeyDown(event) {
    const key=activation(event);
    if (!key) return;
    consume(event);
    if (!event.repeat && enabled(event.currentTarget)) pressed.set(event.currentTarget,key);
}
export function buttonKeyUp(event) {
    const key=activation(event);
    if (!key) return;
    consume(event);
    const target=event.currentTarget,previous=pressed.get(target);
    pressed.delete(target);
    if (previous===key && enabled(target)) target.click();
}
