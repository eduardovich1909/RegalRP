<script>
    import {caseCoverArt} from './case-cover-art.mjs';
    import './case-cover-art.css';
    import keys_0 from './art/keys_0.png';
    import keys_1 from './art/keys_1.png';
    import keys_2 from './art/keys_2.png';
    import keys_3 from './art/keys_3.png';
    import keys_4 from './art/keys_4.png';
    import keys_5 from './art/keys_5.png';
    import keys_6 from './art/keys_6.png';
    import keys_7 from './art/keys_7.png';
    import keys_8 from './art/keys_8.png';
    import keys_9 from './art/keys_9.png';
    import keys_10 from './art/keys_10.png';
    import keys_11 from './art/keys_11.png';
    import keys_12 from './art/keys_12.png';
    import keys_13 from './art/keys_13.png';
    import keys_14 from './art/keys_14.png';
    import keys_15 from './art/keys_15.png';
    import keys_16 from './art/keys_16.png';
    import keys_17 from './art/keys_17.png';
    import keys_18 from './art/keys_18.png';
    import keys_19 from './art/keys_19.png';
    import keys_20 from './art/keys_20.png';
    import keys_21 from './art/keys_21.png';
    const sources=Object.freeze({keys_0,keys_1,keys_2,keys_3,keys_4,keys_5,keys_6,keys_7,keys_8,keys_9,keys_10,keys_11,keys_12,keys_13,keys_14,keys_15,keys_16,keys_17,keys_18,keys_19,keys_20,keys_21});
    export let image='';
    $: cover=caseCoverArt(image);
</script>
{#if cover}
    <div class="regal-case-symbol regal-case-illustration" data-theme={cover.theme} data-family={cover.family} aria-hidden="true">
        <img class="regal-cover-art" src={sources[image]} alt="" draggable="false" data-asset={cover.file}/>
    </div>
{:else}
    <div class="regal-case-symbol regal-case-illustration regal-cover-unavailable" aria-hidden="true"><span>Обложка недоступна</span></div>
{/if}
