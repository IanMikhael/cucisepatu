(()=>{'use strict';
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const shoe='<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 7v11h18v-5l-8-2-5-5-2 4-3-3zm1 8h16M9 9l-2 3m5-1-2 2"/></svg>';
const brand=`<a class="brand" href="/Home"><span class="mark">${shoe}</span><span>MyKicksBuddy</span></a>`;
const defs=[['hero','Hero Banner','Judul, gambar utama, tombol'],['services','Layanan & Harga','Otomatis dari Kelola Layanan'],['steps','Cara Kerja','4 langkah layanan'],['gallery','Galeri Sebelum–Sesudah','Foto dokumentasi'],['reviews','Testimoni Pelanggan','3 ulasan'],['location','Lokasi & Jam Buka','Alamat, peta, jam operasional'],['promo','Promo Musiman','Banner promo']];
let data={title:'Sepatu Kotor? Bikin Kinclong Lagi di MyKicksBuddy',subtitle:'Cuci, unyellowing, dan repaint sepatu dengan hasil rapi. Pantau status pengerjaan sepatumu kapan saja dengan nomor resi.',cta:'Cek Status Pesanan',stat1:'1.200+',stat2:'4,9 / 5',stat3:'1–4 hari',address:'Jl. Kaliurang Km 5, Sleman, Yogyakarta',hours:'Senin–Sabtu 09.00–21.00 · Minggu 10.00–18.00',phone:'0812–0000–1234',order:defs.map(d=>d[0]),enabled:Object.fromEntries(defs.map(d=>[d[0],d[0]!=='promo'])),headings:{services:'Pilih perawatan yang pas untuk sepatumu',steps:'Gampang, cukup 4 langkah',gallery:'Hasil nyata: sebelum & sesudah',reviews:'Kata mereka tentang MyKicksBuddy',location:'Kunjungi toko kami',promo:'Promo Musiman'}};
// Existing L1 prototype content is the compatibility default for Stage 1 publications.
data.steps = [
    {title:'Datang ke toko',description:'Bawa sepatumu ke MyKicksBuddy, tanpa perlu daftar akun.'},
    {title:'Kasir catat & foto',description:'Kasir mencatat sepatu, layanan, dan memotret kondisi awal sepatu.'},
    {title:'Pantau statusnya',description:'Cek status dan jam tiap tahap pengerjaan pakai nomor resi & nomor HP.'},
    {title:'Ambil sepatu',description:'Tunjukkan resi saat sepatu berstatus Siap Diambil.'}
];
data.gallery = [
    {caption:'Unyellowing Care · Nike AF1',beforeReference:'yellow',afterReference:'deep',beforeImage:null,afterImage:null},
    {caption:'Repaint & Recolor · Converse',beforeReference:'fast',afterReference:'paint',beforeImage:null,afterImage:null}
];
data.reviews = [
    {name:'Dimas P.',quote:'Sol AF1 yang kuning jadi putih lagi. Bisa cek progresnya dari HP, jadi nggak perlu bolak-balik tanya.',rating:5},
    {name:'Nadia R.',quote:'Titip 3 sepatu sekaligus, rinciannya jelas per sepatu. Hasil deep clean-nya rapi banget.',rating:5},
    {name:'Fajar A.',quote:'Ada foto sebelum-sesudahnya, jadi yakin sepatuku ditangani dengan baik.',rating:5}
];
data.promo = {description:'',image:null};
let selected='hero',dirty=false; const app=document.querySelector('#app');
const defaults = JSON.parse(JSON.stringify(data));
const isCms = app.dataset.page === 'cms';
const previewElement = document.getElementById('cms-preview-data');
let publishing = false, imageBusy = false;
const photo=(type,cls='')=>`<div role="img" aria-label="${esc(type==='hero'?'Perawatan sepatu putih':type)}" class="photo ${type==='hero'?'hero-photo':type} ${cls}"></div>`;
const heading=(id,tag,sub='')=>`<div class="section-header"><span class="eyebrow">${tag}</span><h2>${esc(data.headings[id])}</h2>${sub?`<p>${sub}</p>`:''}</div>`;
let serviceData = [];
let serviceState = 'loading';
const rupiah = new Intl.NumberFormat('id-ID',{minimumFractionDigits:0,maximumFractionDigits:2});
function safeServiceImage(value) {
    return typeof value==='string' && value===value.trim() &&
        /^\/(?:uploads\/services|images)\/[a-zA-Z0-9_-]+\.(?:jpe?g|png|webp)$/i.test(value) ? value : null;
}
function readServices(rows) {
    if(!Array.isArray(rows))throw Error('Daftar layanan tidak valid.');
    return rows.map(row=>{
        if(!row||typeof row.name!=='string'||!row.name.trim()||
            typeof row.description!=='string'||typeof row.price!=='number'||!Number.isFinite(row.price)||row.price<0||
            typeof row.estimateLabel!=='string'||!row.estimateLabel.trim())
            throw Error('Data layanan tidak valid.');
        return {name:row.name,description:row.description,price:row.price,estimateLabel:row.estimateLabel,imageUrl:safeServiceImage(row.imageUrl)};
    });
}
async function loadServices() {
    serviceState='loading';serviceData=[];
    try {
        const response=await fetch('/Home/Services',{cache:'no-store',credentials:'same-origin'});
        if(!response.ok||response.redirected)throw Error();
        serviceData=readServices(await response.json());serviceState='ready';
    } catch {
        serviceState='error';
        // No mock services or demo prices when the database is unavailable.
    }
}
function serviceCard(service) {
    const image=service.imageUrl;
    return `<article class="card service"><div class="service-media">${image?`<img class="photo service-photo" src="${esc(image)}" alt="Foto ${esc(service.name)}" loading="lazy" decoding="async">`:''}<div class="photo photo-empty service-placeholder" ${image?'hidden':''}>Belum ada foto</div></div><div class="card-body"><h3>${esc(service.name)}</h3>${service.description?`<p>${esc(service.description)}</p>`:''}<small>Estimasi ${esc(service.estimateLabel)}</small><span class="price">Rp ${rupiah.format(service.price)}</span></div></article>`;
}
function serviceSection() {
    let catalog;
    if(serviceState==='loading')catalog='<p class="service-notice" role="status">Memuat daftar layanan...</p>';
    else if(serviceState==='error')catalog='<div class="service-notice" role="status">Daftar layanan belum dapat dimuat. <button type="button" id="retry-services" class="button">Coba lagi</button></div>';
    else if(serviceData.length===0)catalog='<p class="service-notice" role="status">Belum ada layanan aktif saat ini.</p>';
    else catalog='<div class="grid4">'+serviceData.map(serviceCard).join('')+'</div>';
    return `<section class="section" id="services"><div class="wrap">${heading('services','LAYANAN & HARGA','Satu kali datang bisa titip beberapa sepatu sekaligus, dan tiap sepatu boleh pilih lebih dari satu layanan.')}${catalog}</div></section>`;
}
function bindServiceUi() {
    const section=document.getElementById('services');
    if(!section)return;
    section.querySelectorAll('.service-photo').forEach(img=>{
        const fallback=()=>{
            img.hidden=true;
            img.parentElement.querySelector('.service-placeholder').hidden=false;
        };
        img.addEventListener('error',fallback,{once:true});
        if(img.complete&&img.naturalWidth===0)fallback();
    });
    section.querySelector('#retry-services')?.addEventListener('click',refreshServices);
}
async function refreshServices() {
    const current=document.getElementById('services');
    if(!current)return;
    const pending=loadServices();
    current.outerHTML=serviceSection();
    await pending;
    const updated=document.getElementById('services');
    if(updated){updated.outerHTML=serviceSection();bindServiceUi();}
}
const imageReferences = new Set(['fast','deep','yellow','paint']);
const isImage = value => typeof value==='string' && /^data:image\/(png|jpeg);base64,[a-zA-Z0-9+/=]+$/.test(value);
function assetPhoto(image,reference,alt,cls='') {
    if(isImage(image)) return '<img class="photo custom-photo '+cls+'" src="'+esc(image)+'" alt="'+esc(alt)+'" loading="lazy" decoding="async">';
    if(imageReferences.has(reference)) return photo(reference,cls);
    return '<div class="photo photo-empty '+cls+'" role="img" aria-label="'+esc(alt)+'">Belum ada foto</div>';
}
function initials(name) {
    return name.trim().split(/\s+/).slice(0,2).map(x=>Array.from(x)[0]||'').join('').toUpperCase();
}
function section(id) {
    switch(id) {
        case 'hero':return `<section class="hero" id="hero"><div class="wrap"><div><span class="eyebrow">Jasa cuci & perawatan sepatu · Sleman, Yogyakarta</span><h1>${esc(data.title)}</h1><p>${esc(data.subtitle)}</p><div class="actions"><a class="button primary" href="/Tracking">${esc(data.cta)}</a>${data.enabled.services?'<a class="button" href="#services">Lihat Layanan &amp; Harga</a>':''}</div><div class="stats">${[['stat1','pasang dirawat'],['stat2','rating pelanggan'],['stat3','waktu pengerjaan']].map(([k,l])=>`<div><strong>${esc(data[k])}</strong><small>${l}</small></div>`).join('')}</div></div>${photo('hero')}</div></section>`;
        case 'services':return serviceSection();
        case 'steps':return `<section class="section tint" id="steps"><div class="wrap">${heading(id,'CARA KERJA')}<div class="grid4">${data.steps.map((step,i)=>`<article class="card step"><span class="number">${i+1}</span><h3>${esc(step.title)}</h3><p>${esc(step.description)}</p></article>`).join('')}</div></div></section>`;
        case 'gallery':return `<section class="section" id="gallery"><div class="wrap">${heading(id,'GALERI','Setiap sepatu didokumentasikan sebelum dan sesudah dikerjakan.')}<div class="gallery-grid">${data.gallery.map(pair=>`<article class="card comparison"><div class="comparison-images"><div>${assetPhoto(pair.beforeImage,pair.beforeReference,'Sebelum: '+pair.caption)}<small>Sebelum</small></div><div>${assetPhoto(pair.afterImage,pair.afterReference,'Sesudah: '+pair.caption)}<small>Sesudah</small></div></div><h3>${esc(pair.caption)}</h3></article>`).join('')}</div></div></section>`;
        case 'reviews':return `<section class="section tint" id="reviews"><div class="wrap">${heading(id,'TESTIMONI')}<div class="reviews">${data.reviews.map(review=>`<article class="card review"><div class="stars" aria-label="${review.rating} dari 5 bintang">${'★'.repeat(review.rating)}<span class="stars-empty">${'☆'.repeat(5-review.rating)}</span></div><p>“${esc(review.quote)}”</p><div class="person"><span class="avatar">${esc(initials(review.name))}</span>${esc(review.name)}</div></article>`).join('')}</div></div></section>`;
        case 'location':return `<section class="section" id="location"><div class="wrap location"><div><span class="eyebrow">LOKASI & JAM BUKA</span><h2>${esc(data.headings[id])}</h2><small>Alamat</small><p>${esc(data.address)}</p><small>Jam buka</small><p>${esc(data.hours)}</p><small>Telepon</small><p>${esc(data.phone)}</p><a class="button primary" target="_blank" rel="noopener" href="https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(data.address)}">Buka di Google Maps</a></div><a class="map" target="_blank" rel="noopener" href="https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(data.address)}">⌖ Peta lokasi toko</a></div></section>`;
        case 'promo':return `<section class="section tint" id="promo"><div class="wrap"><div class="promo-banner ${isImage(data.promo.image)?'has-image':''}"><div><span class="eyebrow">PROMO</span><h2>${esc(data.headings.promo)}</h2><p>${esc(data.promo.description)}</p></div>${isImage(data.promo.image)?assetPhoto(data.promo.image,null,'Banner '+data.headings.promo,'promo-photo'):''}</div></div></section>`;
        default:return '';
    }
}
const navigationLabels={services:'Layanan',steps:'Cara Kerja',gallery:'Galeri',reviews:'Testimoni',location:'Lokasi',promo:'Promo'};
function navigationLinks() {
    return data.order.filter(id=>data.enabled[id]&&Object.prototype.hasOwnProperty.call(navigationLabels,id))
        .map(id=>`<a href="#${id}">${navigationLabels[id]}</a>`).join('');
}
function landing() {
    const links=navigationLinks();
    app.innerHTML=`${previewElement?'<div class="preview-banner">Pratinjau — perubahan belum diterbitkan</div>':''}
        <header class="topbar"><div class="wrap">${brand}
            ${links?`<nav class="landing-desktop-nav" aria-label="Navigasi halaman">${links}</nav><details class="landing-mobile-nav"><summary>Menu</summary><nav aria-label="Navigasi halaman mobile">${links}</nav></details>`:''}
            <a class="button primary landing-track" href="/Tracking">Cek Status Pesanan</a>
        </div></header>
        <main>${data.order.filter(id=>data.enabled[id]).map(section).join('')}</main>
        <aside class="cta"><div class="wrap"><div><h2>Sudah titip sepatu?</h2><p>Masukkan nomor resi dan nomor HP untuk melihat detail pesananmu.</p></div><a class="button" href="/Tracking">Cek Status Pesanan</a></div></aside>
        <footer><div class="wrap"><span>© ${new Date().getFullYear()} MyKicksBuddy · Jasa cuci &amp; perawatan sepatu</span><span>Konten halaman ini dikelola Admin melalui menu Halaman Depan (CMS)</span></div></footer>`;
    applyImage();bindServiceUi();
    app.querySelectorAll('.landing-mobile-nav a').forEach(link=>link.addEventListener('click',()=>{link.closest('details').open=false;}));
}
function landingError() {
    app.innerHTML=`<header class="topbar"><div class="wrap">${brand}<a class="button primary" href="/Tracking">Cek Status Pesanan</a></div></header>
        <main class="section"><div class="wrap"><div class="service-notice" role="status"><h2>Halaman depan belum dapat dimuat</h2><p>Coba lagi untuk melihat informasi terkini. Cek status pesanan tetap dapat diakses.</p><button type="button" class="button" id="retry-page">Muat ulang</button></div></div></main>`;
    $('retry-page').onclick=()=>location.reload();
}
function applyImage(){if(/^data:image\/(png|jpeg);base64,[a-zA-Z0-9+/=]+$/.test(data.image||'')){document.querySelectorAll('.hero-photo').forEach(el=>{el.style.backgroundImage=`url("${data.image}")`;el.style.backgroundSize='cover';el.style.backgroundPosition='center';});}}

const $ = id => document.getElementById(id);
const limits = {title:160,subtitle:1000,cta:50,stat1:100,stat2:100,stat3:100,address:300,hours:200,phone:80,heading:160};
const names = {title:'Judul utama',subtitle:'Subjudul',cta:'Teks tombol utama',stat1:'Statistik 1',stat2:'Statistik 2',stat3:'Statistik 3',address:'Alamat',hours:'Jam buka',phone:'Telepon'};

function mergeContent(saved) {
    if (!saved || typeof saved !== 'object' || Array.isArray(saved)) throw Error('Konten tidak valid.');
    const next = JSON.parse(JSON.stringify(defaults));
    for (const key of Object.keys(names)) {
        if (saved[key] !== undefined) {
            if (typeof saved[key] !== 'string') throw Error('Konten tidak valid.');
            next[key] = saved[key];
        }
    }
    if (saved.order !== undefined) {
        if (!Array.isArray(saved.order) || saved.order.length !== defs.length ||
            new Set(saved.order).size !== defs.length || !defs.every(([id]) => saved.order.includes(id)))
            throw Error('Urutan konten tidak valid.');
        next.order = [...saved.order];
    }
    for (const [key, kind] of [['headings','string'],['enabled','boolean']]) {
        if (saved[key] !== undefined) {
            if (!saved[key] || typeof saved[key] !== 'object' || Array.isArray(saved[key])) throw Error('Konten tidak valid.');
            for (const id of Object.keys(next[key])) {
                if (saved[key][id] !== undefined) {
                    if (typeof saved[key][id] !== kind) throw Error('Konten tidak valid.');
                    next[key][id] = saved[key][id];
                }
            }
        }
    }
    if (saved.image != null) {
        if (typeof saved.image !== 'string' || (saved.image && !/^data:image\/(png|jpeg);base64,[a-zA-Z0-9+/=]+$/.test(saved.image))) throw Error('Gambar tidak valid.');
        next.image = saved.image;
    }
    const object = v => v && typeof v === 'object' && !Array.isArray(v);
    const optionalImage = v => v == null || v === '' ? null : (isImage(v)?v:(()=>{throw Error('Foto konten tidak valid.');})());
    const optionalReference = v => v == null || v === '' ? null : (imageReferences.has(v)?v:(()=>{throw Error('Referensi gambar tidak valid.');})());
    if (saved.steps !== undefined) {
        if (!Array.isArray(saved.steps) || saved.steps.length!==4 ||
            !saved.steps.every(v=>object(v)&&typeof v.title==='string'&&typeof v.description==='string')) throw Error('Cara Kerja tidak valid.');
        next.steps=saved.steps.map(v=>({title:v.title,description:v.description}));
    }
    if (saved.gallery !== undefined) {
        if (!Array.isArray(saved.gallery)||saved.gallery.length>3||
            !saved.gallery.every(v=>object(v)&&typeof v.caption==='string')) throw Error('Galeri tidak valid.');
        next.gallery=saved.gallery.map(v=>({caption:v.caption,
            beforeImage:optionalImage(v.beforeImage),afterImage:optionalImage(v.afterImage),
            beforeReference:optionalReference(v.beforeReference),afterReference:optionalReference(v.afterReference)}));
    }
    if (saved.reviews !== undefined) {
        if (!Array.isArray(saved.reviews)||saved.reviews.length!==3||
            !saved.reviews.every(v=>object(v)&&typeof v.name==='string'&&typeof v.quote==='string'&&Number.isInteger(v.rating)&&v.rating>=1&&v.rating<=5)) throw Error('Testimoni tidak valid.');
        next.reviews=saved.reviews.map(v=>({name:v.name,quote:v.quote,rating:v.rating}));
    }
    if (saved.promo !== undefined) {
        if (!object(saved.promo)||typeof saved.promo.description!=='string') throw Error('Promo tidak valid.');
        next.promo={description:saved.promo.description,image:optionalImage(saved.promo.image)};
    }
    for (const key of ['publishedAt','publishedBy'])
        if (typeof saved[key] === 'string') next[key] = saved[key];
    return next;
}

function publicationText() {
    if (!data.publishedAt) return 'Konten awal mengikuti referensi desain.';
    const date = new Date(data.publishedAt);
    if (!Number.isFinite(date.getTime())) return 'Konten sudah diterbitkan.';
    const day = new Intl.DateTimeFormat('id-ID',{day:'numeric',month:'short',year:'numeric',timeZone:'Asia/Jakarta'}).format(date);
    const time = new Intl.DateTimeFormat('id-ID',{hour:'2-digit',minute:'2-digit',hourCycle:'h23',timeZone:'Asia/Jakarta'}).format(date).replace(':','.');
    return 'Terakhir diterbitkan ' + day + ' · ' + time + ' WIB' + (data.publishedBy ? ' oleh ' + data.publishedBy + ' (Admin).' : '.');
}

function status(message, error=false) {
    const el = $('cms-status');
    if (!el) return;
    el.textContent = message;
    $('cms-statusbar').classList.toggle('is-error', error);
}

function refreshStatus() {
    status(publicationText() + (dirty ? ' Ada perubahan belum diterbitkan.' : ''));
}

function markDirty() {
    dirty = true;
    const badge = $('cms-editor-badge');
    if (badge) {badge.textContent = 'Belum diterbitkan';badge.classList.add('is-dirty');}
    refreshStatus();
}

function syncActions() {
    $('cms-preview').disabled = publishing || imageBusy;
    $('cms-publish').disabled = publishing || imageBusy;
    $('cms-publish').textContent = publishing ? 'Menerbitkan...' : 'Simpan & Terbitkan';
    $('cms-columns').inert = publishing || imageBusy;
    $('cms-columns').setAttribute('aria-busy', String(publishing || imageBusy));
    app.querySelectorAll('[data-image-button]').forEach(b=>{b.disabled=publishing||imageBusy;});
}

function validateDraft() {
    for (const [key,label] of Object.entries(names)) {
        const value = data[key];
        if (typeof value !== 'string' || !value.trim() || value.length > limits[key]) {
            status(label + ' wajib diisi, maksimal ' + limits[key] + ' karakter.', true);
            return false;
        }
    }
    for (const [id,heading] of Object.entries(data.headings)) {
        if (typeof heading !== 'string' || !heading.trim() || heading.length > limits.heading) {
            status('Judul bagian ' + defs.find(d=>d[0]===id)[1] + ' wajib diisi, maksimal 160 karakter.', true);
            return false;
        }
    }
    const valid=(value,max)=>typeof value==='string'&&value.trim()&&value.length<=max;
    if(data.steps.length!==4||data.steps.some(v=>!valid(v.title,100)||!valid(v.description,500))){
        status('Lengkapi empat langkah Cara Kerja.',true);return false;
    }
    if(data.gallery.length>3||(data.enabled.gallery&&data.gallery.length===0)){
        status('Galeri aktif memerlukan minimal satu pasangan foto (maksimal tiga).',true);return false;
    }
    if(data.gallery.some(v=>!valid(v.caption,160)||!(isImage(v.beforeImage)||imageReferences.has(v.beforeReference))||
        !(isImage(v.afterImage)||imageReferences.has(v.afterReference)))){
        status('Lengkapi keterangan dan kedua foto pada setiap pasangan Galeri.',true);return false;
    }
    if(data.reviews.length!==3||data.reviews.some(v=>!valid(v.name,100)||!valid(v.quote,600)||!Number.isInteger(v.rating)||v.rating<1||v.rating>5)){
        status('Lengkapi nama, ulasan, dan rating 1–5 pada ketiga Testimoni.',true);return false;
    }
    if(typeof data.promo.description!=='string'||data.promo.description.length>1000||
        (data.enabled.promo&&!data.promo.description.trim())){
        status('Isi deskripsi Promo Musiman sebelum mengaktifkannya.',true);return false;
    }
    return true;
}

function field(key, label, area=false, value=data[key]) {
    const id = 'cms-field-' + key;
    return '<div class="cms-field"><label for="'+id+'">'+label+'</label>' +
        (area
            ? '<textarea id="'+id+'" data-key="'+key+'" rows="3" maxlength="'+limits[key]+'" required>'+esc(value)+'</textarea>'
            : '<input id="'+id+'" data-key="'+key+'" value="'+esc(value)+'" maxlength="'+limits[key]+'" required>') +
        '</div>';
}

function detailField(kind,index,key,label,max,area=false) {
    const obj=kind==='promo'?data.promo:data[kind][index],id='cms-'+kind+'-'+index+'-'+key;
    const attr=' id="'+id+'" data-detail-kind="'+kind+'" data-detail-index="'+index+'" data-detail-key="'+key+'" maxlength="'+max+'"';
    return '<div class="cms-field"><label for="'+id+'">'+esc(label)+'</label>'+
        (area?'<textarea'+attr+' rows="3">'+esc(obj[key])+'</textarea>':'<input'+attr+' value="'+esc(obj[key])+'">')+'</div>';
}
function uploadBox(kind,index,key,label,image,reference,hero=false) {
    const id='cms-upload-'+kind+'-'+index+'-'+key;
    return '<div class="cms-picture-field"><span class="cms-picture-label">'+esc(label)+'</span>'+
        '<div class="cms-picture-row">'+(hero?photo('hero'):assetPhoto(image,reference,label))+
        '<div><button type="button" class="cms-outline" data-image-button="'+id+'">'+(image||reference||hero?'Ganti Gambar':'Unggah Gambar')+'</button>'+
        '<input id="'+id+'" type="file" accept="image/jpeg,image/png" data-upload-kind="'+kind+'" data-upload-index="'+index+'" data-upload-key="'+key+'" hidden>'+
        '<small>JPG/PNG, maks. 2 MB</small></div></div></div>';
}
function renderDetail() {
    switch(selected){
        case 'hero':return field('title','Judul utama')+field('subtitle','Subjudul',true)+
            '<div class="cms-field-grid">'+field('cta','Teks tombol utama')+
            '<div class="cms-field"><label for="cms-destination">Tujuan tombol</label><input id="cms-destination" value="Halaman Cek Pesanan" readonly></div></div>'+
            '<div class="cms-field cms-hero-upload">'+uploadBox('hero',0,'image','Gambar banner',data.image,null,true)+'</div>'+
            '<div class="cms-field-grid cms-triple">'+field('stat1','Statistik 1')+field('stat2','Statistik 2')+field('stat3','Statistik 3')+'</div>'+
            '<p class="cms-note">Harga dan daftar layanan di halaman depan diambil otomatis dari menu Kelola Layanan, jadi admin tidak perlu mengubahnya dua kali.</p>';
        case 'services':return field('heading','Judul bagian',false,data.headings.services)+
            '<p class="cms-note">Nama, harga, gambar, dan estimasi layanan dikelola melalui menu Kelola Layanan.</p><a class="cms-outline cms-service-link" href="/Dashboard/Services">Kelola Layanan</a>';
        case 'steps':return field('heading','Judul bagian',false,data.headings.steps)+
            '<div class="cms-detail-list">'+data.steps.map((v,i)=>'<section class="cms-subcard"><h3>Langkah '+(i+1)+'</h3>'+
                detailField('steps',i,'title','Judul langkah',100)+detailField('steps',i,'description','Deskripsi',500,true)+'</section>').join('')+'</div>';
        case 'gallery':return field('heading','Judul bagian',false,data.headings.gallery)+
            '<div class="cms-detail-header"><span>'+data.gallery.length+' dari 3 pasangan foto</span>'+
            '<button class="cms-outline" type="button" id="cms-add-pair" '+(data.gallery.length>=3?'disabled':'')+'>+ Tambah Pasangan</button></div>'+
            '<div class="cms-detail-list">'+data.gallery.map((v,i)=>'<section class="cms-subcard"><div class="cms-detail-header"><h3>Pasangan '+(i+1)+'</h3>'+
                '<button type="button" class="cms-remove" data-remove-pair="'+i+'">Hapus</button></div>'+
                detailField('gallery',i,'caption','Keterangan / nama layanan',160)+
                '<div class="cms-pair">'+uploadBox('gallery',i,'beforeImage','Sebelum',v.beforeImage,v.beforeReference)+
                uploadBox('gallery',i,'afterImage','Sesudah',v.afterImage,v.afterReference)+'</div></section>').join('')+'</div>'+
            (data.gallery.length===0?'<p class="cms-note">Belum ada pasangan foto. Tambahkan foto sebelum dan sesudah untuk menayangkan Galeri.</p>':'');
        case 'reviews':return field('heading','Judul bagian',false,data.headings.reviews)+
            '<div class="cms-detail-list">'+data.reviews.map((v,i)=>'<section class="cms-subcard"><h3>Testimoni '+(i+1)+'</h3><div class="cms-field-grid">'+
                detailField('reviews',i,'name','Nama pelanggan',100)+
                '<div class="cms-field"><label for="cms-rating-'+i+'">Rating (1–5)</label><select id="cms-rating-'+i+'" data-detail-kind="reviews" data-detail-index="'+i+'" data-detail-key="rating">'+
                [1,2,3,4,5].map(n=>'<option value="'+n+'" '+(n===v.rating?'selected':'')+'>'+n+' bintang</option>').join('')+'</select></div></div>'+
                detailField('reviews',i,'quote','Isi ulasan',600,true)+'</section>').join('')+'</div>';
        case 'location':return field('heading','Judul bagian',false,data.headings.location)+field('address','Alamat',true)+field('hours','Jam buka')+field('phone','Telepon')+
            '<div class="cms-field"><label>Tujuan peta</label><a class="cms-outline cms-service-link" id="cms-map-link" href="https://www.google.com/maps/search/?api=1&query='+encodeURIComponent(data.address)+'" target="_blank" rel="noopener">Buka di Google Maps</a></div>'+
            '<p class="cms-note">Tautan peta mengikuti alamat toko yang diisi.</p>';
        case 'promo':return field('heading','Judul bagian',false,data.headings.promo)+detailField('promo',0,'description','Deskripsi promo',1000,true)+
            uploadBox('promo',0,'image','Gambar promo (opsional)',data.promo.image,null)+
            (data.promo.image?'<button type="button" class="cms-remove" id="cms-remove-promo-image">Hapus gambar promo</button>':'')+
            '<p class="cms-note">Aktifkan Promo Musiman di daftar bagian untuk menayangkannya pada halaman depan.</p>';
    }
    return '';
}
async function handleUpload(input) {
    const file=input.files?.[0],kind=input.dataset.uploadKind,index=Number(input.dataset.uploadIndex),key=input.dataset.uploadKey;
    input.value='';
    if(!file)return;
    if(!['image/jpeg','image/png'].includes(file.type)||file.size>2*1024*1024||file.size===0){
        status('Gunakan JPG atau PNG berukuran maksimal 2 MB.',true);return;
    }
    imageBusy=true;syncActions();
    try{
        const src=await new Promise((resolve,reject)=>{
            const reader=new FileReader();
            reader.onload=()=>resolve(reader.result);
            reader.onerror=reject;
            reader.readAsDataURL(file);
        });
        const test=new Image();test.src=src;await test.decode();
        if(!test.naturalWidth||!test.naturalHeight||!isImage(src))throw Error();
        if(kind==='hero')data.image=src;
        else if(kind==='promo')data.promo.image=src;
        else if(kind==='gallery'&&data.gallery[index]){
            data.gallery[index][key]=src;
            data.gallery[index][key==='beforeImage'?'beforeReference':'afterReference']=null;
        }
        markDirty();choices();editor();
    }catch{
        status('Gambar tidak dapat dibaca. Gunakan file JPG atau PNG yang valid.',true);
    }finally{imageBusy=false;syncActions();}
}
function editor() {
    $('cms-editor').innerHTML='<div class="cms-editor-head"><h2>Ubah Bagian: '+defs.find(d=>d[0]===selected)[1]+'</h2>'+
        '<span id="cms-editor-badge" class="cms-editor-badge '+(dirty?'is-dirty':'')+'">'+(dirty?'Belum diterbitkan':'Tersimpan')+'</span></div>'+renderDetail();
    $('cms-editor').querySelectorAll('[data-key]').forEach(el=>el.addEventListener('input',()=>{
        if(el.dataset.key==='heading')data.headings[selected]=el.value;
        else data[el.dataset.key]=el.value;
        if(el.dataset.key==='address'&&$('cms-map-link'))$('cms-map-link').href='https://www.google.com/maps/search/?api=1&query='+encodeURIComponent(el.value);
        markDirty();
    }));
    $('cms-editor').querySelectorAll('[data-detail-key]').forEach(el=>{
        el.addEventListener(el.tagName==='SELECT'?'change':'input',()=>{
            const kind=el.dataset.detailKind,obj=kind==='promo'?data.promo:data[kind][Number(el.dataset.detailIndex)];
            obj[el.dataset.detailKey]=el.dataset.detailKey==='rating'?Number(el.value):el.value;markDirty();
        });
    });
    $('cms-editor').querySelectorAll('[data-image-button]').forEach(btn=>btn.addEventListener('click',()=>$(btn.dataset.imageButton).click()));
    $('cms-editor').querySelectorAll('[data-upload-kind]').forEach(input=>input.addEventListener('change',()=>handleUpload(input)));
    $('cms-add-pair')?.addEventListener('click',()=>{
        if(data.gallery.length>=3)return;
        data.gallery.push({caption:'',beforeImage:null,afterImage:null,beforeReference:null,afterReference:null});
        markDirty();choices();editor();
        $('cms-gallery-'+(data.gallery.length-1)+'-caption')?.focus();
    });
    $('cms-editor').querySelectorAll('[data-remove-pair]').forEach(btn=>btn.addEventListener('click',()=>{
        if(!window.confirm('Hapus pasangan foto ini dari draf?'))return;
        data.gallery.splice(Number(btn.dataset.removePair),1);markDirty();choices();editor();
    }));
    $('cms-remove-promo-image')?.addEventListener('click',()=>{data.promo.image=null;markDirty();editor();});
    applyImage();syncActions();
}

function moveSection(id, target) {
    const old = data.order.indexOf(id);
    if(old<0||target<0||target>=data.order.length||target===old) return;
    data.order.splice(target,0,data.order.splice(old,1)[0]);
    choices();markDirty();
}

function choices() {
    $('cms-sections').innerHTML=data.order.map(id=>{
        const d=defs.find(x=>x[0]===id);
        const info=id==='gallery'?data.gallery.reduce((n,p)=>n+Number(Boolean(p.beforeImage||p.beforeReference))+Number(Boolean(p.afterImage||p.afterReference)),0)+' foto dokumentasi':
            id==='steps'?data.steps.length+' langkah layanan':id==='reviews'?data.reviews.length+' ulasan':d[2];
        return '<div class="cms-section-choice '+(selected===id?'is-selected ':'')+(!data.enabled[id]?'is-disabled':'')+'" data-id="'+id+'">'+
            '<span class="cms-grip" draggable="true" title="Seret untuk mengubah urutan" aria-hidden="true">⠿</span>'+
            '<button type="button" class="cms-choose" data-select="'+id+'" aria-pressed="'+String(selected===id)+'">'+d[1]+'<small>'+esc(info)+'</small></button>'+
            '<input type="checkbox" class="cms-switch" role="switch" aria-label="Tampilkan '+d[1]+'" data-toggle="'+id+'" '+(data.enabled[id]?'checked':'')+'></div>';
    }).join('');
    $('cms-sections').querySelectorAll('[data-select]').forEach(b=>b.onclick=()=>{
        selected=b.dataset.select;choices();editor();
    });
    $('cms-sections').querySelectorAll('[data-toggle]').forEach(b=>b.onchange=()=>{
        data.enabled[b.dataset.toggle]=b.checked;
        b.closest('.cms-section-choice').classList.toggle('is-disabled', !b.checked);
        markDirty();
    });
    let dragged;
    $('cms-sections').querySelectorAll('.cms-section-choice').forEach(el=>{
        el.querySelector('.cms-grip').ondragstart=e=>{
            dragged=el.dataset.id;e.dataTransfer.effectAllowed='move';e.dataTransfer.setData('text/plain',dragged);
        };
        el.querySelector('.cms-grip').ondragend=()=>{
            dragged=null;$('cms-sections').querySelectorAll('.is-drag-over').forEach(x=>x.classList.remove('is-drag-over'));
        };
        el.ondragover=e=>{
            if(!dragged) return;e.preventDefault();e.dataTransfer.dropEffect='move';el.classList.add('is-drag-over');
        };
        el.ondragleave=()=>el.classList.remove('is-drag-over');
        el.ondrop=e=>{
            if(!dragged) return;e.preventDefault();
            const from=dragged;dragged=null;el.classList.remove('is-drag-over');
            moveSection(from,data.order.indexOf(el.dataset.id));
        };
    });
    const i=data.order.indexOf(selected);
    $('cms-up').disabled=i<=0;
    $('cms-down').disabled=i>=data.order.length-1;
}

function cms() {
    app.innerHTML=
        '<header class="cms-head"><div><h1>Kelola Halaman Depan</h1><p>Atur isi halaman depan yang dilihat pelanggan. Perubahan tampil setelah diterbitkan.</p></div>'+
        '<div class="cms-actions"><button type="button" id="cms-preview" class="cms-outline">Lihat Pratinjau</button>'+
        '<button type="button" id="cms-publish" class="cms-primary">Simpan &amp; Terbitkan</button></div></header>'+
        '<div class="cms-statusbar" id="cms-statusbar" role="status" aria-live="polite"><strong>Tayang</strong><span id="cms-status"></span></div>'+
        '<div class="cms-columns" id="cms-columns"><section class="cms-panel"><h2>Bagian Halaman</h2>'+
        '<p class="cms-hint">Seret ⠿ untuk mengubah urutan. Matikan untuk menyembunyikan bagian.</p>'+
        '<div id="cms-sections" class="cms-sections"></div><div class="cms-order-controls"><button type="button" id="cms-up" class="cms-outline">Naikkan</button>'+
        '<button type="button" id="cms-down" class="cms-outline">Turunkan</button></div></section>'+
        '<section class="cms-panel" id="cms-editor"></section></div>';
    refreshStatus();choices();editor();
    for(const [id,delta] of [['cms-up',-1],['cms-down',1]])
        $(id).onclick=()=>moveSection(selected,data.order.indexOf(selected)+delta);
    $('cms-preview').onclick=()=>{
        if(!validateDraft()) return;
        const form=$('cms-preview-form');
        form.elements.payload.value=JSON.stringify(data);
        form.submit();
        form.elements.payload.value='';
    };
    $('cms-publish').onclick=async()=>{
        if(publishing||imageBusy||!validateDraft()) return;
        publishing=true;syncActions();
        try {
            const token=$('cms-preview-form').querySelector('[name=__RequestVerificationToken]').value;
            const response=await fetch('/Cms/Publish',{method:'POST',headers:{'Content-Type':'application/json','RequestVerificationToken':token},
                body:JSON.stringify(data),cache:'no-store',credentials:'same-origin'});
            if(response.redirected) throw Error('Sesi Admin berakhir. Login kembali untuk menerbitkan perubahan.');
            if(!response.ok){
                let message='Gagal menerbitkan. Coba lagi.';
                try{const result=await response.json();if(typeof result.message==='string')message=result.message;}catch{}
                throw Error(message);
            }
            data=mergeContent(await response.json());dirty=false;choices();editor();refreshStatus();
        } catch(error){status(error.message||'Gagal menerbitkan. Coba lagi.',true);}
        finally{publishing=false;syncActions();}
    };
    window.addEventListener('beforeunload',e=>{if(dirty||publishing){e.preventDefault();e.returnValue='';}});
}

async function init() {
    if(isCms){
        try{
            const response=await fetch('/Cms/Content',{cache:'no-store',credentials:'same-origin'});
            if(!response.ok||response.redirected) throw Error();
            data=mergeContent(await response.json());
        }catch{
            app.innerHTML='<div class="cms-statusbar is-error" role="alert">Konten gagal dimuat. Muat ulang halaman sebelum mengubah atau menerbitkan konten.</div><button type="button" class="cms-outline" id="cms-retry">Muat ulang</button>';
            $('cms-retry').onclick=()=>location.reload();return;
        }
        cms();return;
    }
    try{
        if(previewElement) data=mergeContent(JSON.parse(previewElement.textContent));
        else{
            const response=await fetch('/Cms/Content',{cache:'no-store',credentials:'same-origin'});
            if(!response.ok||response.redirected)throw Error();
            data=mergeContent(await response.json());
        }
    }catch{
        if(previewElement){app.textContent='Pratinjau tidak dapat dimuat. Kembali ke editor CMS.';return;}
        landingError();return;
    }
    landing();
    // Load only the public catalog when the services section is enabled.
    if(data.enabled.services)await refreshServices();
}
init();
})();
