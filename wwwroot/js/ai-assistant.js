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
 const patterns=[
  {re:/^(?:создай|добавь)\s+(?:карточку\s+)?оборудован\w*\s*:\s*(.+)$/i,type:'equipment',method:'POST',url:'/api/ai/data/equipment',map:equipmentFieldMap},
  {re:/^(?:измени|обнови)\s+(?:карточку\s+)?оборудован\w*\s+#?(\d+)\s*:\s*(.+)$/i,type:'equipment',method:'PUT',url:'/api/ai/data/equipment/',map:equipmentFieldMap},
  {re:/^(?:создай|добавь)\s+(?:карточку\s+)?сотрудник\w*\s*:\s*(.+)$/i,type:'staff',method:'POST',url:'/api/ai/data/staff',map:staffFieldMap},
  {re:/^(?:измени|обнови)\s+(?:карточку\s+)?сотрудник\w*\s+#?(\d+)\s*:\s*(.+)$/i,type:'staff',method:'PUT',url:'/api/ai/data/staff/',map:staffFieldMap}
 ];
 for(const p of patterns){const m=msg.trim().match(p.re);if(!m)continue;
  const id=p.method==='PUT'?m[1]:null,raw=p.method==='PUT'?m[2]:m[1],payload=parseActionFields(raw,p.map);
  const required=p.type==='equipment'?'name':'fullName';
  if(p.method==='POST'&&!payload[required]){add('assistant','Не хватает обязательного поля. Укажи '+(p.type==='equipment'?'наименование':'ФИО')+' в формате поле=значение.',true);return true;}
  if(p.type==='staff'&&p.method==='POST'&&!payload.staffCategory)payload.staffCategory='Врач';
  const summary=Object.entries(payload).map(([k,v])=>k+': '+v).join('\n');
  history.push({role:'user',content:msg});add('user',msg);
  if(!window.confirm((p.method==='POST'?'Создать':'Изменить')+' запись '+(p.type==='equipment'?'оборудования':'сотрудника')+(id?' #'+id:'')+'?\n\n'+summary+'\n\nПодтверди действие.')){const note='Изменение отменено. Запись в базе не менялась.';history.push({role:'assistant',content:note});add('assistant',note);save();return true;}
  try{
   payload.confirmed=true;const token=document.querySelector('#aiAntiforgery input[name="__RequestVerificationToken"]')?.value||'';
   const response=await fetch(p.url+(id||''),{method:p.method,headers:{'Content-Type':'application/json','RequestVerificationToken':token},body:JSON.stringify(payload)});
   const data=await response.json();if(!response.ok)throw new Error(data.error||'Не удалось сохранить запись.');
   const note='Запись сохранена. '+(p.type==='equipment'?'Оборудование':'Сотрудник')+': '+data.name+' (ID '+data.id+').';
   history.push({role:'assistant',content:note});add('assistant',note);save();
  }catch(e){add('assistant',e.message||'Ошибка сохранения.',true);}
  return true;
 }
 return false;
}
async function runLocalAction(msg){
 if(await runMutationCommand(msg))return true;
 const lower=msg.toLowerCase();
 if(/экспорт|выгруз|скачай|сформируй.*(excel|эксель|отч[её]т)/i.test(msg)){
  const type=/сотрудник|персонал|работник/i.test(lower)?'staff':/договор/i.test(lower)?'contracts':/журнал то|истори.*то|обслуживан|\\bто\\b/i.test(lower)?'maintenance':'equipment';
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
async function sendMessage(value){const msg=(value||'').trim();if(!msg||busy||msg.length>4000)return;if(messages.querySelector('.ai-welcome'))messages.innerHTML='';if(await runLocalAction(msg)){input.value='';input.style.height='42px';return;}history.push({role:'user',content:msg});add('user',msg);save();input.value='';input.style.height='42px';busy=true;send.disabled=true;const typing=document.createElement('div');typing.id='aiTyping';typing.className='ai-typing';typing.innerHTML='<i></i><i></i><i></i>';messages.appendChild(typing);messages.scrollTop=messages.scrollHeight;
try{const r=await fetch('/api/ai/chat',{method:'POST',headers:{'Content-Type':'application/json','Accept':'application/json'},body:JSON.stringify({message:msg})});const d=await r.json();document.getElementById('aiTyping')?.remove();if(!r.ok)throw new Error(d.error||'Не удалось получить ответ.');const reply=d.reply||'Модель вернула пустой ответ.';history.push({role:'assistant',content:reply});add('assistant',reply);save();}
catch(err){document.getElementById('aiTyping')?.remove();add('assistant',err.message||'Ошибка соединения с локальной моделью.',true);}
finally{busy=false;send.disabled=false;input.focus();}}
form.addEventListener('submit',e=>{e.preventDefault();sendMessage(input.value);});input.addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.shiftKey){e.preventDefault();form.requestSubmit();}});input.addEventListener('input',()=>{input.style.height='42px';input.style.height=Math.min(input.scrollHeight,120)+'px';});
newChat.addEventListener('click',()=>{if(busy)return;history=[];save();render();input.focus();});render();checkStatus();
})();