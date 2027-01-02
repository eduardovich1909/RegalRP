import type { HandlingProfile, HandlingFields } from './handlingProfiles';

interface Reference {
    trim: string;
    massKg: number;
    massBasis: string;
    maxKmh: number;
    optionalMaxKmh?: number;
    maxIsMinimum?: boolean;
    zeroTo100Seconds?: number;
    zeroTo200Seconds?: number;
    drivetrain: string;
    gearbox: string;
    sources: string[];
}
export interface Candidate extends HandlingProfile {reference:Reference}
// The owner explicitly opted into the first 12 preliminary profiles on
// 2027-01-02. Later additions are disabled unless explicitly promoted.
const firstReleaseModels=new Set(['apriora','camry','bmwm5','ferrari488','bmwm3','bmwm8','bmwi8','audirs7','bmwx5','bmwx6','audir8','ngtr']);
function candidate(model:string,reference:Reference,fields:HandlingFields):Candidate{
    return {model,state:firstReleaseModels.has(model)?'active':'candidate',reference,fields};
}
// Reference trims are hypotheses until the installed mesh/variant is verified.
// Manufacturer figures are goals, not measured GTA physics. Handling values
// below are preliminary calibration seeds; the owner opted into 12 before in-game measurements.
export const handlingCandidates: readonly Candidate[] = [
    candidate('apriora',{trim:'Lada Priora sedan, 1.6 16V (2008–2010 reference)',massKg:1088,massBasis:'curb',maxKmh:183,zeroTo100Seconds:11.5,drivetrain:'FWD',gearbox:'5MT',sources:['https://static.lada.ru/vaz/files/exp_manual/re_lada_priora_22-10-08.pdf#page=82','https://static.lada.ru/files/manuals/re_lada_priora_10-09-10.pdf#page=91']},
        {fMass:1088,fDriveBiasFront:1,nInitialDriveGears:5,fInitialDriveForce:.15,fInitialDriveMaxFlatVel:183,fBrakeForce:.64,fTractionCurveMax:1.93,fTractionCurveMin:1.70,fSuspensionForce:1.8,fAntiRollBarForce:.50}),
    candidate('camry',{trim:'Toyota Camry XV70 facelift, 3.5 V6 (Russian market reference)',massKg:1690,massBasis:'midpoint of 1680–1700 kg curb range',maxKmh:220,zeroTo100Seconds:7.7,drivetrain:'FWD',gearbox:'8AT',sources:['https://www.toyota.ru/media/download/docs/pricelist/f4gEv5__camry-pricelist.pdf#page=1','https://www.toyota.ru/media-show-pdf/Toyota%20Camry?slug=mvxxex__camry.pdf#page=23']},
        {fMass:1690,fDriveBiasFront:1,nInitialDriveGears:8,fInitialDriveForce:.23,fInitialDriveMaxFlatVel:220,fBrakeForce:.76,fTractionCurveMax:2.08,fTractionCurveMin:1.88,fSuspensionForce:2.0,fAntiRollBarForce:.65}),
    candidate('bmwm5',{trim:'BMW M5 Competition F90, 2019 reference',massKg:1865,massBasis:'DIN without driver',maxKmh:250,optionalMaxKmh:305,zeroTo100Seconds:3.3,drivetrain:'rear-biased M xDrive AWD',gearbox:'8AT',sources:['https://www.press.bmwgroup.com/global/article/attachment/T0295532EN/430426#page=3','https://www.press.bmwgroup.com/global/article/attachment/T0280678EN/412670#page=2']},
        {fMass:1865,fDriveBiasFront:.32,nInitialDriveGears:8,fInitialDriveForce:.39,fInitialDriveMaxFlatVel:250,fBrakeForce:1.02,fTractionCurveMax:2.49,fTractionCurveMin:2.24,fSuspensionForce:2.7,fAntiRollBarForce:.92}),
    candidate('ferrari488',{trim:'Ferrari 488 GTB, 2015 reference',massKg:1475,massBasis:'curb with common options',maxKmh:325,maxIsMinimum:true,zeroTo200Seconds:8.3,drivetrain:'RWD',gearbox:'7DCT',sources:['https://techinfo-test.ferrari.com/static/security/files/158#page=41','https://cdn.ferrari.com/cms/network/media/pdf/2016_02_02_-_ferrari_-_fy15_results_presentation_2.pdf#page=12','https://cdn.ferrari.com/cms/network/media/pdf/2015-Annual-Report.pdf#page=56','https://cdn.ferrari.com/cms/network/media/pdf/2015-Annual-Report.pdf#page=37']},
        {fMass:1475,fDriveBiasFront:0,nInitialDriveGears:7,fInitialDriveForce:.46,fInitialDriveMaxFlatVel:325,fBrakeForce:1.16,fTractionCurveMax:2.73,fTractionCurveMin:2.45,fSuspensionForce:3.15,fAntiRollBarForce:1.10}),
    candidate('bmwm3',{trim:'BMW M3 F80 sedan, 2014 DCT reference',massKg:1560,massBasis:'DIN DCT without driver',maxKmh:250,optionalMaxKmh:280,zeroTo100Seconds:4.1,drivetrain:'RWD',gearbox:'7DCT',sources:['https://www.press.bmwgroup.com/bulgaria/article/attachment/T0179565BG/265218#page=1','https://www.press.bmwgroup.com/south-africa/article/attachment/T0187882EN/275204#page=2','https://www.press.bmwgroup.com/netherlands/article/detail/T0160924NL/bmw-m3-sedan-en-m4-coup%C3%A9-zetten-nieuwe-maatstaven']},
        {fMass:1560,fDriveBiasFront:0,nInitialDriveGears:7,fInitialDriveForce:.34,fInitialDriveMaxFlatVel:250,fBrakeForce:.94,fTractionCurveMax:2.40,fTractionCurveMin:2.16,fSuspensionForce:2.6,fAntiRollBarForce:.91}),
    candidate('bmwm8',{trim:'BMW M8 Competition F92 coupe, 2022 reference',massKg:1900,massBasis:'DIN without driver',maxKmh:250,optionalMaxKmh:305,zeroTo100Seconds:3.2,drivetrain:'rear-biased M xDrive AWD',gearbox:'8AT',sources:['https://www.press.bmwgroup.com/france/article/attachment/T0364999FR/518561#page=1','https://www.press.bmwgroup.com/france/article/attachment/T0364999FR/518561#page=2','https://www.press.bmwgroup.com/france/article/detail/T0296222FR/nouvelles-bmw-m8-competition-coup%C3%A9-et-bmw-m8-competition-cabriolet']},
        {fMass:1900,fDriveBiasFront:.30,nInitialDriveGears:8,fInitialDriveForce:.40,fInitialDriveMaxFlatVel:250,fBrakeForce:1.04,fTractionCurveMax:2.54,fTractionCurveMin:2.29,fSuspensionForce:2.85,fAntiRollBarForce:1.03}),
    candidate('bmwi8',{trim:'BMW i8 coupe, 2018 reference',massKg:1535,massBasis:'DIN without driver',maxKmh:250,zeroTo100Seconds:4.4,drivetrain:'hybrid AWD with independent axles',gearbox:'rear 6AT + front 2AT; no gear count override until tested',sources:['https://www.press.bmwgroup.com/netherlands/article/attachment/T0276595NL/398496#page=1','https://www.press.bmwgroup.com/africa-dom-easteurope/article/detail/T0276830EN/the-new-bmw-i8-roadster-the-new-bmw-i8-coupe?language=en','https://www.press.bmwgroup.com/united-kingdom/article/detail/T0276644EN_GB/the-new-bmw-i8-roadster-and-coup%C3%A9?language=en']},
        {fMass:1535,fDriveBiasFront:.39,fInitialDriveForce:.32,fInitialDriveMaxFlatVel:250,fBrakeForce:.92,fTractionCurveMax:2.32,fTractionCurveMin:2.10,fSuspensionForce:2.48,fAntiRollBarForce:.88}),
    candidate('audirs7',{trim:'Audi RS 7 Sportback C8 600 PS, 2024 reference',massKg:2075,massBasis:'unladen without driver',maxKmh:250,zeroTo100Seconds:3.6,drivetrain:'quattro AWD',gearbox:'8AT',sources:['https://uploads.audi-mediacenter.com/system/production/car_motorizations/1185/file_en/8e06a44da501d26d1aa26806c124c1e4b90d507f/eTD-Audi-RS7-Sportback-TFSI-441kW_240613.pdf?1718375697=']},
        {fMass:2075,fDriveBiasFront:.40,nInitialDriveGears:8,fInitialDriveForce:.37,fInitialDriveMaxFlatVel:250,fBrakeForce:1.00,fTractionCurveMax:2.44,fTractionCurveMin:2.20,fSuspensionForce:2.57,fAntiRollBarForce:.95}),
    candidate('bmwx5',{trim:'BMW X5 M Competition F95, 2020 reference',massKg:2310,massBasis:'DIN without driver',maxKmh:250,optionalMaxKmh:285,zeroTo100Seconds:3.8,drivetrain:'M xDrive AWD',gearbox:'8AT',sources:['https://www.press.bmwgroup.com/global/article/attachment/T0301292EN/439567#page=3','https://www.press.bmwgroup.com/canada/article/detail/T0301389FR/les-nouveaux-bmw-x5m-et-x6m-2020?language=fr']},
        {fMass:2310,fDriveBiasFront:.40,nInitialDriveGears:8,fInitialDriveForce:.35,fInitialDriveMaxFlatVel:250,fBrakeForce:.91,fTractionCurveMax:2.30,fTractionCurveMin:2.04,fSuspensionForce:2.36,fAntiRollBarForce:1.12}),
    candidate('bmwx6',{trim:'BMW X6 M Competition F96, 2020 reference',massKg:2295,massBasis:'DIN without driver',maxKmh:250,optionalMaxKmh:285,zeroTo100Seconds:3.8,drivetrain:'M xDrive AWD',gearbox:'8AT',sources:['https://www.press.bmwgroup.com/belux/article/attachment/T0301351FR/439039#page=3','https://www.press.bmwgroup.com/canada/article/detail/T0301389FR/les-nouveaux-bmw-x5m-et-x6m-2020?language=fr']},
        {fMass:2295,fDriveBiasFront:.39,nInitialDriveGears:8,fInitialDriveForce:.352,fInitialDriveMaxFlatVel:250,fBrakeForce:.93,fTractionCurveMax:2.32,fTractionCurveMin:2.06,fSuspensionForce:2.42,fAntiRollBarForce:1.15}),
    candidate('audir8',{trim:'Audi R8 Coupe V10 performance quattro, 2019–2023 reference',massKg:1595,massBasis:'curb per manufacturer press release',maxKmh:331,zeroTo100Seconds:3.1,drivetrain:'quattro AWD',gearbox:'7DCT',sources:['https://www.audi-mediacenter.com/en/the-audi-r8-until-2024-updated-dynamics-for-the-high-performance-sports-car-11734/download#page=10','https://uploads.audi-mediacenter.com/system/production/car_motorizations/841/file_en/f63f9f26d582242b813de001a7b6f9d2971edbfb/eTD_Audi_R8_Coupe_V10performance_quattro_456_kW_230113.pdf?1698933786=&disposition=attachment#page=1']},
        {fMass:1595,fDriveBiasFront:.30,nInitialDriveGears:7,fInitialDriveForce:.44,fInitialDriveMaxFlatVel:331,fBrakeForce:1.10,fTractionCurveMax:2.66,fTractionCurveMin:2.39,fSuspensionForce:3.0,fAntiRollBarForce:1.09}),
    candidate('ngtr',{trim:'Nissan GT-R R35 2017 Premium reference; duplicate DLC load order not yet confirmed',massKg:1752,massBasis:'minimum curb',maxKmh:315,drivetrain:'ATTESA AWD',gearbox:'6DCT',sources:['https://www.nissan-cdn.net/content/dam/Nissan/in/brochures/Nissan_GT-R_Brochure_oct.pdf#page=28','https://www-europe.nissan-cdn.net/content/dam/Nissan/za/brochures/2017%20GTR%20R35.pdf#page=24','https://global.nissannews.com/en/releases/160711-01-e']},
        {fMass:1752,fDriveBiasFront:.35,nInitialDriveGears:6,fInitialDriveForce:.40,fInitialDriveMaxFlatVel:315,fBrakeForce:1.02,fTractionCurveMax:2.57,fTractionCurveMin:2.31,fSuspensionForce:2.8,fAntiRollBarForce:1.0}),
];

