(function(){'use strict';
const panel=document.getElementById('aiAssistantPanel');if(!panel)return;
const backdrop=document.getElementById('aiAssistantBackdrop'),toggle=document.getElementById('aiAssistantToggle'),close=document.getElementById('aiAssistantClose'),newChat=document.getElementById('aiNewChat'),form=document.getElementById('aiChatForm'),input=document.getElementById('aiChatInput'),messages=document.getElementById('aiChatMessages'),send=document.getElementById('aiSendButton'),statusText=document.getElementById('aiConnectionText'),dot=document.getElementById('aiConnectionDot');
const key='medicalEquipmentAiChat';let history=[];let busy=false;
try{history=JSON.parse(localStorage.getItem(key)||'[]');if(!Array.isArray(history))history=[];}catch(_){history=[];}
function open(){panel.classList.add('is-open');backdrop.hidden=false;requestAnimationFrame(()=>backdrop.classList.add('is-visible'));panel.setAttribute('aria-hidden','false');document.body.style.overflow='hidden';input.focus();checkStatus();}
function shut(){panel.classList.remove('is-open');backdrop.classList.remove('is-visible');panel.setAttribute('aria-hidden','true');document.body.style.overflow='';setTimeout(()=>{if(!panel.classList.contains('is-open'))backdrop.hidden=true;},280);}
toggle.addEventListener('click',()=>{if(panel.classList.contains('is-open'))shut();else open();});close.addEventListener('click',shut);backdrop.addEventListener('click',shut);document.addEventListener('keydown',e=>{if(e.key==='Escape'&&panel.classList.contains('is-open'))shut();});
function setStatus(ok,t){statusText.textContent=t;dot.classList.toggle('is-online',ok);dot.classList.toggle('is-offline',!ok);}
async function checkStatus(){try{const r=await fetch('/api/ai/status');const d=await r.json();setStatus(!!d.available,d.available?'Локальная модель подключена · '+(d.model||'Ollama'):'Локальная модель не запущена');}catch(_){setStatus(false,'Помощник временно недоступен');}}
function save(){try{localStorage.setItem(key,JSON.stringify(history.slice(-40)));}catch(_){}}
function add(role,text,error){const el=document.createElement('div');el.className='ai-message '+(role==='user'?'ai-message-user':'ai-message-assistant')+(error?' ai-message-error':'');el.textContent=text;messages.appendChild(el);messages.scrollTop=messages.scrollHeight;}
function welcome(){messages.innerHTML='<div class="ai-welcome"><div class="ai-welcome-icon">✦</div><h2>Чем могу помочь?</h2><p>Помогу искать записи в базе, проверять полноту карточек и готовить выгрузки.</p><div class="ai-suggestions"><button type="button" class="ai-suggestion" data-prompt="Как организовать учёт медицинского оборудования?"><span>▦</span> Организация учёта оборудования</button><button type="button" class="ai-suggestion" data-prompt="Какие документы следует хранить на медицинское оборудование?"><span>▤</span> Документы на оборудование</button><button type="button" class="ai-suggestion" data-prompt="Проверь полноту карточек оборудования и покажи замечания."><span>✓</span> Проверка карточек оборудования</button><button type="button" class="ai-suggestion" data-prompt="Найди оборудование с просроченным техническим обслуживанием."><span>◷</span> Просроченное ТО</button><button type="button" class="ai-suggestion" data-prompt="Сформируй Excel-отчёт по оборудованию."><span>⇩</span> Выгрузить оборудование в Excel</button></div></div>';}
function render(){messages.innerHTML='';if(!history.length){welcome();return;}history.forEach(m=>add(m.role,m.content));}
messages.addEventListener('click',e=>{const b=e.target.closest('[data-prompt]');if(b){input.value=b.dataset.prompt;input.focus();}});
const equipmentFieldMap={'name':'name','наименование':'name','inventorynumber':'inventoryNumber','инвентарный номер':'inventoryNumber','registrationnumber':'registrationNumber','номер ру':'registrationNumber','serialnumber':'serialNumber','серийный номер':'serialNumber','manufacturer':'manufacturer','производитель':'manufacturer','model':'model','модель':'model','inventorytype':'inventoryType','тип':'inventoryType','classrisk':'classRisk','класс риска':'classRisk','location':'location','кабинет':'location','место установки':'location','responsibleperson':'responsiblePerson','ответственный':'responsiblePerson','nextmaintenancedate':'nextMaintenanceDate','следующее то':'nextMaintenanceDate','дата планового то':'nextMaintenanceDate','maintenanceorganization':'maintenanceOrganization','организация то':'maintenanceOrganization','maintenanceorganizationlicensenumber':'maintenanceOrganizationLicenseNumber','номер лицензии':'maintenanceOrganizationLicenseNumber','maintenancecontractnumber':'maintenanceContractNumber','договор то':'maintenanceContractNumber','maintenancecontractvalidfrom':'maintenanceContractValidFrom','договор действует с':'maintenanceContractValidFrom','договор с':'maintenanceContractValidFrom','maintenancecontractvaliduntil':'maintenanceContractValidUntil','договор до':'maintenanceContractValidUntil','срок договора':'maintenanceContractValidUntil','isactive':'isActive','в эксплуатации':'isActive'};
const staffFieldMap={'fullname':'fullName','фио':'fullName','фамилия имя отчество':'fullName','personnelnumber':'personnelNumber','табельный номер':'personnelNumber','staffcategory':'staffCategory','категория':'staffCategory','категория персонала':'staffCategory','position':'position','должность':'position','medicalspecialty':'medicalSpecialty','специальность':'medicalSpecialty','department':'department','подразделение':'department','employmenttype':'employmentType','вид договора':'employmentType','accreditationnumber':'accreditationNumber','номер аккредитации':'accreditationNumber','accreditationvaliduntil':'accreditationValidUntil','аккредитация до':'accreditationValidUntil','nextmedicalexamdate':'nextMedicalExamDate','следующий медосмотр':'nextMedicalExamDate','медосмотр до':'nextMedicalExamDate','soutclass':'soutClass','класс соут':'soutClass','isactive':'isActive','работает':'isActive'};
function parseActionFields(raw,map){
 const result={};for(const part of raw.split(';')){const i=part.indexOf('=');if(i<1)continue;const key=part.slice(0,i).trim().toLowerCase(),field=map[key];if(!field)continue;let value=part.slice(i+1).trim();if(field==='isActive'){value=/^(да|true|1|работает|в эксплуатации)$/i.test(value);}if(value!=='')result[field]=value;}
 return result;
}
async function runMutationCommand(msg){
 const text=msg.trim();
 const createEquipment=/^(?:создай|добавь)\s+(?:карточку\s+)?оборуд[а-яё]*/i.test(text);
 const createStaff=/^(?:создай|добавь)\s+(?:карточку\s+)?сотрудник[а-яё]*/i.test(text);
 const updateEquipment=text.match(/^(?:измени|обнови)\s+(?:карточку\s+)?оборуд[а-яё]*\s+#?(\d+)\s*:?\s*(.*)$/i);
 const updateStaff=text.match(/^(?:измени|обнови)\s+(?:карточку\s+)?сотрудник[а-яё]*\s+#?(\d+)\s*:?\s*(.*)$/i);
 if(!createEquipment&&!createStaff&&!updateEquipment&&!updateStaff)return false;
 const type=(createEquipment||updateEquipment)?'equipment':'staff',method=(updateEquipment||updateStaff)?'PUT':'POST';
 const id=updateEquipment?.[1]||updateStaff?.[1]||null;
 let raw=(updateEquipment?.[2]??updateStaff?.[2]??text.replace(/^(?:создай|добавь)\s+(?:карточку\s+)?(?:оборуд[а-яё]*|сотрудник[а-яё]*)\s*:?\s*/i,'')).trim();
 const map=type==='equipment'?equipmentFieldMap:staffFieldMap;
 let payload=parseActionFields(raw,map);
 if(method==='POST'&&!Object.keys(payload).length){
  const previous=[...history].reverse().find(x=>x.role==='user'&&/^(?:создай|добавь)\s+(?:карточку\s+)?(?:оборуд[а-яё]*|сотрудник[а-яё]*)\s*:/i.test(x.content));
  if(previous)payload=parseActionFields(previous.content.replace(/^[^:]+:/,''),map);
 }
 const required=type==='equipment'?'name':'fullName';
 if(method==='POST'&&!payload[required]){
  add('assistant',type==='equipment'?'Чтобы создать оборудование, укажи: наименование=...; инвентарный номер=...; производитель=...':'Чтобы создать сотрудника, укажи: ФИО=...; категория=...',true);return true;
 }
 if(type==='staff'&&method==='POST'&&!payload.staffCategory)payload.staffCategory='Врач';
 if(!Object.keys(payload).length){add('assistant','Не указаны поля для изменения.',true);return true;}
 const labels={name:'Наименование',inventoryNumber:'Инвентарный номер',manufacturer:'Производитель',model:'Модель',registrationNumber:'Номер РУ',serialNumber:'Заводской номер',location:'Кабинет'};
 const summary=Object.entries(payload).map(([k,v])=>(labels[k]||k)+': '+v).join('\n');
 history.push({role:'user',content:msg});add('user',msg);
 if(!window.confirm((method==='POST'?'Создать':'Изменить')+' запись '+(type==='equipment'?'оборудования':'сотрудника')+(id?' #'+id:'')+'?\n\n'+summary+'\n\nПодтверди действие.')){
  const note='Изменение отменено. Запись в базе не менялась.';history.push({role:'assistant',content:note});add('assistant',note);save();return true;
 }
 try{
  payload.confirmed=true;const token=document.querySelector('#aiAntiforgery input[name="__RequestVerificationToken"]')?.value||'';
  const response=await fetch('/api/ai/data/'+type+(id?'/'+id:''),{method,headers:{'Content-Type':'application/json','RequestVerificationToken':token},body:JSON.stringify(payload)});
  const data=await response.json();if(!response.ok)throw new Error(data.error||'Не удалось сохранить запись.');
  const note='Запись действительно сохранена в базе. '+(type==='equipment'?'Оборудование':'Сотрудник')+': '+(data.name||payload[required])+' (ID '+data.id+').';
  history.push({role:'assistant',content:note});add('assistant',note);save();
 }catch(e){const note=e.message||'Ошибка сохранения.';history.push({role:'assistant',content:note});add('assistant',note,true);save();}
 return true;
}
async function runLocalAction(msg){
 if(await runMutationCommand(msg))return true;
 const lower=msg.toLowerCase();
 if(/сотруд|персонал|работник|врач/i.test(lower)&&/покажи|назови|список|какие|сколько|перечисл|кто работает|записан/i.test(lower)){
  history.push({role:'user',content:msg});add('user',msg);save();
  try{
   const response=await fetch('/api/ai/data/staff');const data=await response.json();
   if(!response.ok)throw new Error(data.error||'Не удалось прочитать список сотрудников.');
   const items=data.items||[];
   const answer=items.length?'В базе найдено сотрудников: '+data.count+'.\n'+items.map((x,i)=>(i+1)+'. '+x.fullName+' — '+(x.position||'должность не указана')+'; подразделение: '+(x.department||'не указано')+'; статус: '+(x.isActive?'работает':'не работает')+' (ID '+x.id+').').join('\n'):'В базе сотрудников пока нет записей.';
   history.push({role:'assistant',content:answer});add('assistant',answer);save();
  }catch(e){const answer=e.message||'Ошибка чтения списка сотрудников.';history.push({role:'assistant',content:answer});add('assistant',answer,true);save();}
  return true;
 }
 const detailMatch=lower.match(/(?:подробно|покажи карточку|открой карточку|история то).*?(?:оборудован|аппарат).*?(?:id\s*)?#?(\d+)/i);
 if(detailMatch){
  history.push({role:'user',content:msg});add('user',msg);save();
  try{
   const response=await fetch('/api/ai/data/equipment/'+detailMatch[1]);const data=await response.json();
   if(!response.ok)throw new Error(data.error||'Оборудование не найдено.');
   const x=data.equipment, hist=data.maintenanceHistory||[];
   const answer='Карточка оборудования «'+x.name+'» (ID '+x.id+').\nИнвентарный номер: '+(x.inventoryNumber||'не указан')+'. Производитель: '+(x.manufacturer||'не указан')+'. Модель: '+(x.model||'не указана')+'. Кабинет: '+(x.location||'не указан')+'. Следующее ТО: '+(x.nextMaintenanceDate||'не назначено')+'.\nЗаписей в истории ТО: '+hist.length+'.';
   history.push({role:'assistant',content:answer});add('assistant',answer);save();
  }catch(e){const answer=e.message||'Ошибка чтения карточки.';history.push({role:'assistant',content:answer});add('assistant',answer,true);save();}
  return true;
 }
 if(/оборуд|аппарат|медицинск.*издел/i.test(lower)&&/покажи|назови|список|какие|сколько|перечисл|что есть|записан/i.test(lower)){
  history.push({role:'user',content:msg});add('user',msg);save();
  try{
   const response=await fetch('/api/ai/data/equipment');const data=await response.json();
   if(!response.ok)throw new Error(data.error||'Не удалось прочитать базу оборудования.');
   const items=data.items||[];
   const answer=items.length?'В базе найдено записей оборудования: '+data.count+'.\n'+items.map((x,i)=>(i+1)+'. '+x.name+' — инв. № '+(x.inventoryNumber||'не указан')+'; производитель: '+(x.manufacturer||'не указан')+'; модель: '+(x.model||'не указана')+' (ID '+x.id+').').join('\n'):'В базе оборудования пока нет записей.';
   history.push({role:'assistant',content:answer});add('assistant',answer);save();
  }catch(e){const answer=e.message||'Ошибка чтения базы.';history.push({role:'assistant',content:answer});add('assistant',answer,true);save();}
  return true;
 }
 if(/экспорт|выгруз|скачай|сформируй.*(excel|эксель|отч[её]т)/i.test(msg)){
  const type=/сотрудник|персонал|работник/i.test(lower)?'staff':/договор/i.test(lower)?'contracts':/журнал то|истори.*то|обслуживан|\bто\b/i.test(lower)?'maintenance':'equipment';
  history.push({role:'user',content:msg});add('user',msg);
  const note='Готовлю файл отчёта. Если загрузка не началась, повторите запрос.';
  history.push({role:'assistant',content:note});add('assistant',note);save();
  window.location.href='/api/ai/data/export?type='+encodeURIComponent(type);return true;
 }
 if((/проверь|проверка|соответств|нарушен|замечан/i.test(msg)&&/оборуд|карточ|закон|росздрав/i.test(lower))||(/просроч|истека|истёк|истек|сроки/i.test(msg)&&/оборуд|то|договор/i.test(lower))){
  history.push({role:'user',content:msg});add('user',msg);save();
  busy=true;send.disabled=true;
  try{const r=await fetch('/api/ai/data/compliance');const d=await r.json();if(!r.ok)throw new Error(d.error||'Не удалось выполнить проверку.');
   const lines=['Проверка заполненности карточек оборудования','Активных единиц: '+d.activeEquipmentCount,'Найдено замечаний: '+d.findingsCount,''];
   (d.findings||[]).forEach(f=>lines.push('• '+f.equipment+': '+f.issue));
   lines.push('',d.disclaimer);
   const answer=lines.join('\n');history.push({role:'assistant',content:answer});add('assistant',answer);save();
  }catch(e){add('assistant',e.message||'Ошибка проверки.',true);}
  finally{busy=false;send.disabled=false;}return true;
 }
 return false;
}
// Локальный импорт карточки из PDF: сначала распознавание и предпросмотр, затем подтверждение сохранения.
const pdfButton=document.createElement('button');pdfButton.type='button';pdfButton.textContent='PDF';pdfButton.title='Создать оборудование из PDF';pdfButton.setAttribute('aria-label','Создать оборудование из PDF');pdfButton.style.cssText='flex:0 0 auto;border:1px solid var(--ai-border,#d8dce5);border-radius:10px;background:transparent;padding:0 12px;color:inherit;cursor:pointer;font-weight:600;';
const pdfInput=document.createElement('input');pdfInput.type='file';pdfInput.accept='.pdf,application/pdf';pdfInput.hidden=true;pdfInput.setAttribute('aria-label','PDF-файл паспорта оборудования');
form.insertBefore(pdfButton,input);form.appendChild(pdfInput);
pdfButton.addEventListener('click',()=>{if(!busy)pdfInput.click();});
pdfInput.addEventListener('change',async()=>{
 const file=pdfInput.files&&pdfInput.files[0];if(!file)return;
 if(file.size>20*1024*1024){add('assistant','Размер PDF не должен превышать 20 МБ.',true);pdfInput.value='';return;}
 busy=true;send.disabled=false;pdfButton.disabled=true;pdfButton.textContent='Распознаю…';
 const token=document.querySelector('#aiAntiforgery input[name="__RequestVerificationToken"]')?.value||'';
 try{
  const dataForm=new FormData();dataForm.append('file',file);
  const response=await fetch('/api/ai/import-pdf',{method:'POST',headers:{'RequestVerificationToken':token},body:dataForm});
  const result=await response.json();if(!response.ok)throw new Error(result.error||'Не удалось распознать PDF.');
  const source=result.fields||{};const allowed=['name','inventoryNumber','registrationNumber','serialNumber','manufacturer','model','inventoryType','classRisk','location','responsiblePerson','nextMaintenanceDate','maintenanceOrganization','maintenanceOrganizationLicenseNumber','maintenanceContractNumber','maintenanceContractValidFrom','maintenanceContractValidUntil'];
  const labels={name:'Наименование',inventoryNumber:'Инвентарный номер',registrationNumber:'Номер РУ',serialNumber:'Заводской номер',manufacturer:'Производитель',model:'Модель',inventoryType:'Тип оборудования',classRisk:'Класс риска',location:'Место установки',responsiblePerson:'Ответственный',nextMaintenanceDate:'Дата следующего ТО',maintenanceOrganization:'Организация ТО',maintenanceOrganizationLicenseNumber:'Лицензия организации ТО',maintenanceContractNumber:'Номер договора ТО',maintenanceContractValidFrom:'Договор действует с',maintenanceContractValidUntil:'Договор действует до'};
  const payload={};allowed.forEach(key=>{const value=source[key];if(typeof value==='string'&&value.trim())payload[key]=value.trim();});
  if(!payload.name)throw new Error('Не удалось распознать наименование. Проверь PDF или заполни карточку вручную.');
  const preview=allowed.filter(key=>payload[key]).map(key=>(labels[key]||key)+': '+payload[key]).join('\\n');
  const warning=result.warning||'Проверьте распознанные сведения по оригиналу документа.';
  if(!window.confirm('Распознаны данные из файла «'+file.name+'».\\n\\n'+preview+'\\n\\n'+warning+'\\n\\nСохранить новую карточку оборудования?')){
   add('assistant','Импорт отменён. Карточка не создана, база данных не изменялась.');return;
  }
  payload.confirmed=true;
  const saveResponse=await fetch('/api/ai/data/equipment',{method:'POST',headers:{'Content-Type':'application/json','RequestVerificationToken':token},body:JSON.stringify(payload)});
  const saved=await saveResponse.json();if(!saveResponse.ok)throw new Error(saved.error||'Не удалось сохранить оборудование.');
  const message='Оборудование «'+(saved.name||payload.name)+'» создано из PDF. ID записи: '+saved.id+'.';history.push({role:'assistant',content:message});add('assistant',message);save();
 }catch(error){const message=error.message||'Ошибка импорта PDF.';history.push({role:'assistant',content:message});add('assistant',message,true);save();}
 finally{busy=false;send.disabled=false;pdfButton.disabled=false;pdfButton.textContent='PDF';pdfInput.value='';input.focus();}
});
async function sendMessage(value){const msg=(value||'').trim();if(!msg||msg.length>4000)return;if(busy){add('assistant','Сейчас обрабатывается PDF. Дождись завершения распознавания, затем отправь сообщение.',true);return;}if(messages.querySelector('.ai-welcome'))messages.innerHTML='';if(await runLocalAction(msg)){input.value='';input.style.height='42px';return;}history.push({role:'user',content:msg});add('user',msg);save();input.value='';input.style.height='42px';busy=true;send.disabled=true;const typing=document.createElement('div');typing.id='aiTyping';typing.className='ai-typing';typing.innerHTML='<i></i><i></i><i></i>';messages.appendChild(typing);messages.scrollTop=messages.scrollHeight;
try{const r=await fetch('/api/ai/chat',{method:'POST',headers:{'Content-Type':'application/json','Accept':'application/json'},body:JSON.stringify({message:msg,history:history.slice(-10)})});const d=await r.json();document.getElementById('aiTyping')?.remove();if(!r.ok)throw new Error(d.error||'Не удалось получить ответ.');const reply=d.reply||'Модель вернула пустой ответ.';history.push({role:'assistant',content:reply});add('assistant',reply);save();}
catch(err){document.getElementById('aiTyping')?.remove();add('assistant',err.message||'Ошибка соединения с локальной моделью.',true);}
finally{busy=false;send.disabled=false;input.focus();}}
form.addEventListener('submit',e=>{e.preventDefault();sendMessage(input.value);});input.addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.shiftKey){e.preventDefault();form.requestSubmit();}});input.addEventListener('input',()=>{input.style.height='42px';input.style.height=Math.min(input.scrollHeight,120)+'px';});
newChat.addEventListener('click',()=>{if(busy)return;history=[];save();render();input.focus();});render();checkStatus();
})();