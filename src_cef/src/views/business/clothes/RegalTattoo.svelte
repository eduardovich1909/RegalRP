<script>
    import RegalFittingShell from './RegalFittingShell.svelte';
    let {menuData,selectMenu,dictionaryData,selectDictionary,isLoad,purchaseReady,priceType,refCategory=$bindable(),chooseMenu,chooseItem,getName,onBuy,onExit,camera}=$props();
    const categoryNames={Head:'Голова',Torso:'Торс',LeftArm:'Левая рука',RightArm:'Правая рука',LeftLeg:'Левая нога',RightLeg:'Правая нога'};
</script>
<RegalFittingShell kind="tattoo" title="Тату-салон" action="Нанести" {categoryNames} {menuData} {selectMenu} {dictionaryData} {selectDictionary} {priceType} {isLoad} {purchaseReady} bind:refCategory={refCategory} {chooseMenu} {chooseItem} {getName} {onBuy} {onExit} {camera}/>
