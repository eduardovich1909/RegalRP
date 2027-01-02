import { writable, get } from 'svelte/store';
import { charUUID } from 'store/chars';
import { orderedRows } from 'api/phone-gallery.mjs';
import {executeClientToGroup} from "api/rage";

export const isMapLoad = writable(false);

export const isSim = writable(false);

export const phoneDisplayPrefs=writable({brightness:100,doNotDisturb:false,ready:false});
export function acceptPhoneDisplayPrefs(value){
    try{
        const data=typeof value==='string'?JSON.parse(value):value;
        if(!data||!Number.isSafeInteger(data.brightness)||data.brightness<30||data.brightness>100||typeof data.doNotDisturb!=='boolean')return;
        phoneDisplayPrefs.set({brightness:data.brightness,doNotDisturb:data.doNotDisturb,ready:true});
    }catch{}
}
// Native delivers metadata before the actual phone opens. No Photo component
// is mounted here, so an idle phone never downloads gallery images.
export const gallerySnapshot=writable({actor:null,rows:null});
function clearGallery(){gallerySnapshot.set({actor:null,rows:null});}
window.regalPhoneGallery={
    clear:clearGallery,
    replace(actor,raw){
        if(!Number.isSafeInteger(actor)||actor<=0||actor!==get(charUUID))return;
        const rows=orderedRows(raw);if(rows===null){clearGallery();return;}
        gallerySnapshot.set({actor,rows});
    }
};
export const selectedImage = writable(false);
export const selectedImageFunc = writable(false);
charUUID.subscribe(()=>{clearGallery();selectedImage.set(false);selectedImageFunc.set(false);});
export const radioState = writable(false);
export const radioStation = writable(0);


let pageArray=[];
let previousPage=null, restoring=false;
export const currentPage=writable("mainmenu");

currentPage.subscribe(page=>{
    const root=page==="mainmenu"||page==="lockscreen";
    if(root)pageArray=[];
    else if(!restoring&&previousPage&&previousPage!==page)pageArray.push(previousPage);
    previousPage=page;
    executeClientToGroup("finger",root?1:5);
});

export const pageBack=()=>{
    const page=pageArray.pop()||"mainmenu";
    if(page!=="call")selectNumber.set(null);
    restoring=true;
    try{currentPage.set(page);}finally{restoring=false;}
};

export const selectNumber = writable(null);




export const currentWeather = writable("thunder");


export const categoriesList = writable([
    {
        name: "Гос. структуры",
        icon: "gos",
        content: [
            "City Hall",
            "LSPD",
            "EMS",
            "FIB",
            "NEWS",
            "Центр управления",
            "SHERIFF 1",
            "SHERIFF 2",
        ]
    },
    {
        name: "Банды",
        icon: "weapons",
        content: [
            "Marabunta Grande",
            "Vagos",
            "Ballas",
            "The Families",
            "Bloods Street",
        ]
    },
    {
        name: "Мафии",
        icon: "mafia",
        content: [
            "La Cosa Nostra",
            "Русская мафия",
            "Yakuza",
            "Армянская мафия",
        ]
    },
    {
        name: "Работы",
        icon: "licenses",
        content: [
            "Электростанция",
            "Отделение почты",
            "Таксопарк",
            "Автобусный парк",
            "Стоянка газонокосилок",
            "Стоянка дальнобойщиков",
            "Стоянка инкассаторов",
            "Стоянка автомехаников",
        ]
    },
    {
        name: "Подработка",
        icon: "jobs",
        content: [
            "Гражданская шахта 1",
            "Гражданская шахта 2",
            "Гражданская шахта 3",
            "Гражданская шахта 4",
            "Государственная шахта",
            "Лесоруб 1",
            "Лесоруб 2",
            "Лесоруб 3",
            "Лесоруб 4",
            "Лесоруб 5",
        ]
    },
    {
        name: "Ближайшие места",
        icon: "recent",
        content: [

            "Ближайшая аренда мотоциклов",
            "Ближайшая аренда велосипеда",
            "Ближайшая аренда лодки",
           /* "Ближайшая аренда самолета",
            "Ближайшая аренда вертолета",*/
        ]
    },
    {
        name: "Прочее",
        icon: "clubs",
        content: [
            "Автошкола",
            "Казино",
            "Семьи",
            "Арена",
            "Амфитеатр",
            "Humane Labs",
            "Маяк",
            "Охотничий магазин",
            "Главный рынок",
            "Черный рынок",
            "Церковь",
            "Продавец питомцев",
            "Суд",
        ]
    }
])