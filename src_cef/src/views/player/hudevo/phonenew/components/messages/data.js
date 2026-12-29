export const smilesList = [
    "😀",
    "😁",
    "😂",
    "😃",
    "😄",
    "😅",
    "😆",
    "😇",
    "😈",
    "😉",
    "😊",
    "😋",
    "😌",
    "😍",
    "😎",
    "😏",
    "😐",
    "😑",
    "😒",
    "😓",
    "😔",
    "😕",
    "😖",
    "😗",
    "😘",
    "😙",
    "😚",
    "😛",
    "😜",
    "😝",
    "😞",
    "😟",
    "😠",
    "😡",
    "😢",
    "😣",
    "😤",
    "😥",
    "😦",
    "😧",
    "😨",
    "😩",
    "😪",
    "😫",
    "😬",
    "😭",
    "😮",
    "😯",
    "😰",
    "😱",
    "😲",
    "😳",
    "😴",
    "😵",
    "😶",
    "😷",
    "🙁",
    "🙂",
    "🙃",
    "🙄",
    "🤐",
    "🤑",
    "🤒",
    "🤓",
    "🤔",
    "🤕",
    "🤠",
    "🤡",
    "🤢",
    "🤣",
    "🤤",
    "🤥",
    "🤧",
    "🤨",
    "🤩",
    "🤪",
    "🤫",
    "🤬",
    "🤭",
    "🤮",
    "🤯",
    "🧐"
]


export const messageType = {
    text: 0,
    map: 1,
    img: 2,
    sticker: 3
}

export const messageStatus = {
    sent: 0,
    received: 1,
    error: 2
}

export const chatStatusName = [
    "",
    "Онлайн",
    "Был в сети недавно",
    "Печатает.."
]

import { htmlPhoneMessage } from "api/phone-integrity.mjs";
export const formatMessage = htmlPhoneMessage;

export const getMessageUniqueKey = () => {
    const key = Math.floor(Math.random() * (100000 - 0 + 1)) + 1;
    return key;
}

export const inputMaxLength = 140;