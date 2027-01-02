<script>
    let {kind,title='',artId='reward'}=$props();
    const tiers={
        bronze:['#f5cfac','#b97848','#593524'],
        silver:['#fafbff','#a8b1bf','#505a69'],
        gold:['#fff2af','#d6a746','#745116'],
        platinum:['#eafaff','#9cc0d0','#425b70'],
        diamond:['#e2fbff','#7ecfe0','#365f87']
    };
    let metal=$derived(kind==='vip'?(tiers[title.split(' ').at(-1)?.toLowerCase()]||tiers.silver):kind==='exp'?tiers.gold:tiers.silver);
    let id=$derived('regal-art-'+String(artId).replace(/[^a-z0-9_-]/gi,''));
    let bright=$derived('url(#'+id+'-metal)');
    let dark=$derived('url(#'+id+'-edge)');
</script>
<svg class="regal-reward-illustration" viewBox="0 0 112 88" fill="none" role="presentation" aria-hidden="true" data-kind={kind}>
    <defs>
        <linearGradient id={id+'-metal'} x1="0" y1="0" x2="1" y2="1">
            <stop stop-color={metal[0]}/><stop offset="0.44" stop-color={metal[1]}/><stop offset="1" stop-color={metal[2]}/>
        </linearGradient>
        <linearGradient id={id+'-edge'} x1="0" y1="1" x2="1" y2="0">
            <stop stop-color={metal[2]}/><stop offset=".62" stop-color={metal[1]}/><stop offset="1" stop-color={metal[0]}/>
        </linearGradient>
        <linearGradient id={id+'-cash'} x1="0" y1="0" x2="1" y2="1"><stop stop-color="#c0d8a2"/><stop offset=".45" stop-color="#7b9d6b"/><stop offset="1" stop-color="#3b624b"/></linearGradient>
        <linearGradient id={id+'-ruby'} x1="0" y1="0" x2="1" y2="1"><stop stop-color="#f2a797"/><stop offset=".4" stop-color="#b64a4b"/><stop offset="1" stop-color="#5e292f"/></linearGradient>
        <linearGradient id={id+'-plastic'} x1="0" y1="0" x2="1" y2="1"><stop stop-color="#e6ecf0"/><stop offset="1" stop-color="#8d9ba7"/></linearGradient>
        <linearGradient id={id+'-navy'} x1="0" y1="0" x2="1" y2="1"><stop stop-color="#5f7387"/><stop offset="1" stop-color="#263744"/></linearGradient>
    </defs>
    <ellipse cx="56" cy="79" rx="39" ry="5" fill="#0a0a0c" opacity=".5"/>
    {#if kind==='exp'}
        <path d="m35 54-8 26 17-5 8 10 5-27m20-4 8 26-17-5-8 10-5-27" fill="#8d6434" stroke="#d5ae69" stroke-width="1.5"/>
        <circle cx="56" cy="40" r="33" fill={dark} stroke="#5c411e" stroke-width="2"/>
        <circle cx="56" cy="39" r="28" fill="#35312c" stroke="#f5d488" stroke-width="1.5"/>
        <circle cx="56" cy="39" r="24" fill="#65502d" stroke="#a48245" stroke-dasharray="2 5"/>
        <path d="m56 15 8 16 18 3-13 12 3 18-16-8-16 8 3-18-13-12 18-3z" fill={bright} stroke="#fff0ba" stroke-width="1.4" stroke-linejoin="round"/>
        <path d="m56 15 1 25-27-6 18-3zM57 40l12 6 3 18-16-8z" fill="#fff4d0" opacity=".55"/>
    {:else if kind==='cash'}
        <g transform="rotate(-8 56 44)">
            <rect x="13" y="27" width="87" height="43" rx="5" fill="#354c3e" stroke="#152d22" stroke-width="1.5"/>
            <path d="M17 69h79M17 65h79M17 61h79M17 57h79" stroke="#b9c8a6" stroke-width="1.3" opacity=".8"/>
            <rect x="11" y="15" width="88" height="42" rx="5" fill={'url(#'+id+'-cash)'} stroke="#c9d6b8" stroke-width="1.2"/>
            <rect x="17" y="21" width="76" height="30" rx="7" stroke="#345441" stroke-width="1.4"/>
            <ellipse cx="55" cy="36" rx="15" ry="12" fill="#d8e1bd" stroke="#577b53"/>
            <path d="M60 30c-3-4-12-3-12 2s14 3 14 8-10 7-15 2m8-16v19" stroke="#385944" stroke-width="2.7" stroke-linecap="round"/>
            <path d="M21 26h12m-12 4h8m52-4h8m-12 20h12" stroke="#345441" stroke-width="1.5"/>
            <path d="M69 15h12v51l-12 1z" fill="#dfd6b2" stroke="#9f9470" stroke-width="1.1"/>
            <path d="M73 17v46m4-46v46" stroke="#bdb08b" opacity=".6"/>
        </g>
    {:else if kind==='rb'}
        <ellipse cx="70" cy="63" rx="32" ry="12" fill="#582f33" stroke="#d68e7e" stroke-width="1.3"/>
        <path d="M38 58v11c0 7 14 13 32 13s32-6 32-13V58" fill="#723c40" stroke="#3b2429"/>
        <ellipse cx="70" cy="58" rx="32" ry="12" fill={'url(#'+id+'-ruby)'} stroke="#e5ad99"/>
        <circle cx="49" cy="40" r="34" fill="#6e383d" stroke="#361b23" stroke-width="2"/>
        <circle cx="47" cy="38" r="31" fill={'url(#'+id+'-ruby)'} stroke="#f1b4a0" stroke-width="1.3"/>
        <circle cx="47" cy="38" r="25" fill="#642f38" stroke="#d18175" stroke-width="1.6"/>
        <path d="M47 16 65 24v18c0 9-8 15-18 19-10-4-18-10-18-19V24z" fill="#b96a62" stroke="#f5bdab" stroke-width="1.5"/>
        <path d="M38 50V29h10c7 0 10 10 2 13l8 8h-8l-7-8h-1v8zM42 34v4h6c3 0 3-4 0-4z" fill="#f9ded2"/>
    {:else if kind==='vip'}
        <path d="M25 48 16 78l21-5 9 9 10-25m30-9 10 30-21-5-9 9-10-25" fill={dark} stroke="#25252a" stroke-width="1.6"/>
        <path d="m56 5 12 5 13 1 6 11 9 10-3 13 1 13-11 7-8 10-13-2-13 4-10-8-12-5-3-13-7-11 5-12 2-13 13-5 10-8z" fill={bright} stroke="#22242b" stroke-width="2"/>
        <circle cx="56" cy="40" r="30" fill="#24262c" stroke={metal[0]} stroke-width="1.7"/>
        <circle cx="56" cy="40" r="25" fill="#383a43" stroke={metal[1]} stroke-width="1.1"/>
        <path d="m30 34 12-13h28l12 13-26 28z" fill={bright} stroke={metal[0]} stroke-width="1.4" stroke-linejoin="round"/>
        <path d="M30 34h52L56 62 44 34l-2-13m14 41 12-28 2-13" stroke={metal[0]} stroke-width="1.1" fill="none"/>
        <path d="m30 34 12-13 2 13zm26 28 12-28h14z" fill={metal[0]} opacity=".65"/>
        <path d="M33 17c10-7 26-11 39-3" stroke="#fff" stroke-width="1.5" opacity=".45" stroke-linecap="round"/>
    {:else if kind.startsWith('license-')}
        <g transform="rotate(-5 56 44)">
            <rect x="12" y="22" width="90" height="55" rx="8" fill="#34404d"/>
            <rect x="9" y="17" width="91" height="55" rx="8" fill={'url(#'+id+'-plastic)'} stroke="#d8e0e5" stroke-width="1.2"/>
            <path d="M9 25a8 8 0 0 1 8-8h75a8 8 0 0 1 8 8v8H9z" fill={'url(#'+id+'-navy)'}/>
            <path d="M18 25h21m5 0h12m19 0h17" stroke="#c4d1dc" stroke-width="1.3" stroke-linecap="round"/>
            <rect x="16" y="38" width="32" height="26" rx="4" fill="#7d919c" opacity=".56"/>
            <path d="M20 43h22m-22 5h15m-15 5h20m-20 5h12" stroke="#e6eef1" stroke-width="1.4" opacity=".85"/>
            <circle cx="72" cy="49" r="19" fill="#526775" stroke="#dce1e6" stroke-width="1.2"/>
            {#if kind==='license-heli'}
                <path d="M55 48h10l7-8h9l9 7v7H72l-7-4H55z" fill="#edf3f4"/><path d="M72 40v-6m-13 0h26M66 59h21m-7-5v5m-9-5v5" stroke="#edf3f4" stroke-width="1.8" stroke-linecap="round"/>
            {:else if kind==='license-plane'}
                <path d="M73 36c2 0 3 2 3 4v6l14 7v4l-14-3v5l4 3v2l-7-2-7 2v-2l4-3v-5l-14 3v-4l14-7v-6c0-2 1-4 3-4z" fill="#edf3f4"/>
            {:else}
                <path d="M67 36h10v8h8v10h-8v8H67v-8h-8V44h8z" fill="#edf3f4"/>
            {/if}
            <path d="M14 68h80" stroke="#fff" stroke-width="1" opacity=".5"/>
        </g>
    {:else if kind==='sim'}
        <g transform="rotate(10 56 44)">
            <path d="M28 9h36l20 20v49H28z" fill="#263b44" stroke="#111c25" stroke-width="2" stroke-linejoin="round"/>
            <path d="M24 6h36l20 20v48H24z" fill={'url(#'+id+'-navy)'} stroke="#a6bdc7" stroke-width="1.5" stroke-linejoin="round"/>
            <path d="M60 6v20h20" stroke="#a6bdc7"/>
            <rect x="32" y="28" width="40" height="40" rx="6" fill="#bd984e" stroke="#e8c97b" stroke-width="1.3"/>
            <path d="M45 30v14l-7 7v15m19-36v14l7 7v15M33 38h12m12 0h14M33 53h10m15 0h13M50 30v12m0 15v9" stroke="#715824" stroke-width="1.6"/>
            <rect x="45" y="44" width="12" height="13" rx="2" fill="#e7c879" stroke="#8d6d30"/>
            <path d="M29 17h24" stroke="#dfe9e9" stroke-width="2" stroke-linecap="round"/>
        </g>
    {:else}
        <path d="m19 27 37-18 37 18v41L56 84 19 68z" fill="#626876" stroke="#aeb3bc" stroke-width="1.5" stroke-linejoin="round"/>
        <path d="m19 27 37 18 37-18M56 45v39m-19-66 37 18" stroke="#c8ccd3" stroke-width="1.6"/>
        <path d="M25 37h20v22H25z" fill="#30343c"/>
        <path d="M31 44a5 5 0 1 1 7 5c-3 1-4 2-4 4m0 3h.2" stroke="#eee" stroke-width="2.2" stroke-linecap="round"/>
    {/if}
</svg>
