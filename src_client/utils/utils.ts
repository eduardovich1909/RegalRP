// Narrow native boundary: RAGE:MP provides Vector3 and the existing global object.
// All math below keeps the legacy semantics, including signed-hash boundaries.
export interface Vector2 {
    x: number;
    y: number;
}
export interface Vector3 extends Vector2 {
    z: number;
}
export interface NativeUtilities {
    fixHash(model: number): number;
    toInt32(model: number): number;
    toInt64(model: number): number;
    isFloatEqual(a: number, b: number, tol?: number): boolean;
    getCoordsInFront(fX: number, fY: number, fA: number, fDistance: number): Vector2;
    getFrontVector(matrix: Vector3, r: number, v: number): Vector3;
    radiansToDegrees(degrees: number): number;
    degreesToRadians(degrees: number): number;
    getDistance(pos1: Vector3, pos2: Vector3): number;
}

declare const global: {
    formatIntZero: (num: string | number, length: number) => string;
    utils: NativeUtilities;
};
declare const mp: {
    Vector3: new (x: number, y: number, z: number) => Vector3;
};

global.formatIntZero = (num, length) => {
    return ("0" + num).slice(0 - length);
}

global.utils = new class implements NativeUtilities {
    fixHash(model: number): number {
        return this.toInt64(model);
    }
    toInt32(model: number): number {
        return model >= 2147483647 ? model - 4294967295 - 1 : model;
    }
    toInt64(model: number): number {
        return model < 0 ? model + 4294967295 + 1 : model;
    }
    isFloatEqual(a: number, b: number, tol = 0.00001): boolean {
        return Math.abs(a - b) < tol;
    }
    getCoordsInFront(fX: number, fY: number, fA: number, fDistance: number): Vector2 {
        const degreesToRadians = this.degreesToRadians(fA);
        return { x: fX - fDistance * Math.sin(degreesToRadians), y: fY + fDistance * Math.cos(degreesToRadians) };
    }
    getFrontVector(matrix: Vector3, r: number, v: number): Vector3 {
        const { x: x, y: y } = this.getCoordsInFront(matrix.x, matrix.y, r, v);
        return new mp.Vector3(x, y, matrix.z);
    }
    radiansToDegrees(degrees: number): number {
        return degrees * (180 / Math.PI);
    }
    degreesToRadians(degrees: number): number {
        return degrees * (Math.PI / 180);
    }
    getDistance(pos1: Vector3, pos2: Vector3): number {
        return Math.hypot(pos1.x - pos2.x, pos1.y - pos2.y, pos1.z - pos2.z);
    }
}
