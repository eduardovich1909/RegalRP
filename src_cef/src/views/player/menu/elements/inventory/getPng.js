import platinumCoin from '@/views/assets/brand/currency/platinum-coin.png';

import { ItemType, ItemId } from 'json/itemsInfo.js'

const Bool = (text) => {
    return String(text).toLowerCase() === "true";
}

export const getPngToItemId = (data) => {
    let title = data.Name;
    let png = data.Png;

    switch (data.Type)
    {
        case 0:
            const itemInfo = window.getItem (data.ItemId)
            png = getPng (data, itemInfo);

            if (title.length < 1) {
                if (data.ItemId === ItemId.CarCoupon) {
                    title = data.Data.toLowerCase();
                } else {
                    title = itemInfo.Name;
                }
            }
            break;
        case 1:
            switch (data.ItemId)
            {
                case 1:
                    png = document.cloud + "img/roulette/items_13.png";
                    if (title.length < 1)
                        title = "VIP Silver";
                    break;
                case 2:
                    png = document.cloud + "img/roulette/items_14.png";
                    if (title.length < 1)
                        title = "VIP Gold";
                    break;
                case 3:
                    png = document.cloud + "img/roulette/items_15.png";
                    if (title.length < 1)
                        title = "VIP Platinum";
                    break;
                case 4:
                    png = document.cloud + "img/roulette/items_16.png";
                    if (title.length < 1)
                        title = "VIP Diamond";
                    break;
            }
            break;
        case 2:
            png = document.cloud + "img/roulette/items_0.png";
            if (title.length < 1)
                title = "Игровая валюта";
            break;
        case 3:
            png = platinumCoin;
            title = "Regal Coins";
            break;
    }
    return {
        name: title,
        png: png
    }
}

export const isPng = (url) => {
    return /^((ftp|http|https):\/\/)?(www\.)?([A-Za-zА-Яа-я0-9]{1}[A-Za-zА-Яа-я0-9\-]*\.?)*\.{1}[A-Za-zА-Яа-я0-9-]{2,8}(\/([\w#!:.?+=&%@!\-\/])*)?/.test(url);
}

// Specific clothing/vehicle art takes priority when actually packaged. The
// approved inventory pack has category previews for these items, not every
// drawable/texture or vehicle model. Missing variants therefore use the matching
// generic ID without inventing exact clothing or changing unknown-item fallback.
const clothingFolders = {
    [ItemId.Mask]: "masks", [ItemId.Glasses]: "glasses",
    [ItemId.Ears]: "ears", [ItemId.Jewelry]: "accessories",
    [ItemId.Bracelets]: "bracelets", [ItemId.Hat]: "hats",
    [ItemId.Leg]: "legs", [ItemId.Feet]: "shoes",
    [ItemId.Top]: "tops", [ItemId.Undershit]: "undershit",
    [ItemId.Watches]: "watches", [ItemId.Bag]: "bags",
    [ItemId.Gloves]: "gloves",
};

export const getPng = (localItem, iconInfo) => {
    const id = localItem?.ItemId;
    const generic = `inventoryItems/items/${id}.png`;
    const has = (path) => Boolean(window.regalAssets?.has(path));
    const data = typeof localItem?.Data === "string" ? localItem.Data : "";
    let variant = "";
    if (id !== ItemId.BodyArmor && iconInfo?.functionType === ItemType.Clothes) {
        const [drawable = "", texture = "", gender = ""] = data.split("_");
        const folder = clothingFolders[id];
        if (folder && /^\d+$/.test(drawable) && /^\d+$/.test(texture)) {
            const sex = Bool(gender) ? "male" : "female";
            variant = `inventoryItems/clothes/${sex}/${folder}/${Number(drawable)}_${Number(texture)}.png`;
        }
    } else if (id === ItemId.CarCoupon && /^[a-z0-9_]+$/i.test(data)) {
        variant = `inventoryItems/vehicle/${data.toLowerCase()}.png`;
    }
    // Existing exact variant wins; otherwise the local manifest/neutral resource
    // resolver handles any missing ID (including the 70 intentionally unmodified).
    if (variant && (has(variant) || !has(generic))) return document.cloud + variant;
    return document.cloud + generic;
};
