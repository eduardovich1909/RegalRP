from pathlib import Path
root=Path(__file__).resolve().parents[1]
read=lambda path:(root/path).read_text(encoding='utf-8-sig')
server=read('dotnet/resources/NeptuneEvo/Players/Phone/Gallery/Repository.cs')
model=read('dotnet/resources/NeptuneEvo/Players/Phone/Models/PhoneData.cs')
assert 'internal readonly string GalleryScope = System.Guid.NewGuid().ToString("N")' in model
assert 'character?.UUID==actor' in server and 'session.LoggedIn' in server and 'ReferenceEquals(Main.GetPlayerByUUID(actor),player)' in server
assert 'GalleryReadRequests.TryStart' in server and 'requestId,actor,phoneData.GalleryScope,JsonConvert.SerializeObject(phoneData.Gallery)' in server
assert server.count('string.Equals(phoneData.GalleryScope,scope,StringComparison.Ordinal)')==2
assert 'TryAdd(phoneData.Gallery,link' in server and 'TryDelete(phoneData.Gallery,link)' in server
assert 'client.phone.initGallery' not in read('dotnet/resources/NeptuneEvo/Players/Phone/Repository.cs')
client=read('src_client/phone/gallery.js')
assert 'current()||load||now-lastLoad<3000' in client and 'id===actor()' in client
assert 'window.regalPhoneGallery.replace(${owner}, ${JSON.stringify(phoneData.gallery)})' in client
phone=read('src_client/phone/index.js');assert phone.index('mp.events.call(clientName + "gallery.open")')<phone.index('window.hudStore.isHudNewPhone (true')
base='src_cef/src/views/player/hudevo/phonenew/'
store=read(base+'stores.js');assert 'actor!==get(charUUID)' in store and 'charUUID.subscribe(()=>{clearGallery();selectedImage.set(false);selectedImageFunc.set(false);})' in store
for file in ['components/gallery/index.svelte','components/gallery/popup.svelte']:
    page=read(base+file);assert 'gallerySnapshot.subscribe' in page and 'Загрузка фото' not in page and "getGallery" not in page
print('PASS Gallery authenticated scoped metadata, mutation scope, native-open cache and CEF actor reset')
