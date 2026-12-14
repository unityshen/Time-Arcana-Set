using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using HarmonyLib;

namespace ChaosFlame
{
    // Optional, late-bound. Neither this assembly nor the saved loadout requires WoL Arcanos.
    internal static class ArcanosBridge
    {
        private static readonly Dictionary<Type,List<FieldInfo>> clocks=new Dictionary<Type,List<FieldInfo>>();
        private sealed class Pause { internal bool enabled; internal float speed; }
        private static readonly Dictionary<Enemy,Pause> paused=new Dictionary<Enemy,Pause>();
        private static FieldInfo wolEnemy,celestialMode;
        private static bool installed;
        private static void Hook(Harmony patcher,MethodInfo m,string before,string after=null){
            if(m==null || m.IsAbstract || m.ContainsGenericParameters)return;
            try{
                patcher.Patch(m,prefix:new HarmonyMethod(typeof(ArcanosBridge),before),
                    postfix:after==null?null:new HarmonyMethod(typeof(ArcanosBridge),after));
            }catch(Exception e){
                ChaosFlamePlugin.Log.LogWarning("Skipping optional hook "+m.DeclaringType+"."+m.Name+": "+e.GetBaseException().Message);
            }
        }
        internal static void Install()
        {
            if(installed)return;
            foreach(var asm in AppDomain.CurrentDomain.GetAssemblies()){
                if(!string.Equals(asm.GetName().Name,"WolArcanos",StringComparison.OrdinalIgnoreCase))continue;
                installed=true;
                var patcher=new Harmony(ChaosFlamePlugin.PluginId+".arcanos");
                try {
                    // Newer releases attach a shared projectile controller to independent
                    // movers. Discover them by the actual typed field, not a name prefix.
                    var marker=asm.GetType("WolArcanos.ProyectilDelMod");
                    var sword=asm.GetType("WolArcanos.EspadaCelestial");
                    var mode=sword?.GetField("modo",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
                    if(mode!=null && mode.FieldType.IsEnum &&
                       Enum.GetName(mode.FieldType,0)=="Sostenida" && Enum.GetName(mode.FieldType,1)=="Bajando" &&
                       Enum.GetName(mode.FieldType,2)=="Cayendo")celestialMode=mode;
                    var names=new HashSet<string>{"Meteoro","MeteoroGigante","LanzaQueCae","NubeDeGranizo","GotaDeMagma",
                        "ProyectilEnArco","ProyectilRecto","GotaQueCae","EspadaCelestial","JabalinaDelTrueno","NubeDeLluvia","Flecha","LluviaDeFlechas","RocaQueCae",
                        "ColumnaBasalto","ColumnaDeErupcion","FilaDeEspadas","BolaBarro","BolaNieve","Bomba","BombaDeLava",
                        "OndaCombustion","EspadaDeLuz","NubeEsporas","Golondrina","BolaDeHoguera","PiedraHonda","JabalinaDeRayo",
                        "Minitornado","TornadosElementales","AscuaQueVuela","Rayo","PuaDeCactus","FragmentoHielo","OndaDeLuz",
                        "Torbellino","Tormenta","TormentaCaotica","EsferaDelFin","PolvoDeEstrellas","TormentaDelRemolino",
                        "Huracan","FamiliarDeReliquia","TornadoAnimado","ColumnaDeAire",
                        "PlumaDeLuz","GrietaQueRepta","DragonDeCaos","Fugaz","Estocada","GrietaDeCaos","OlaDeCaos",
                        "Taladro","ProyectilDevuelto","NotaDelBardo","Cuchilla","Pulso","Tiburon","Haz","NubeVapor","OndaDelPacto",
                        // Free-standing ground hazards, delayed attacks and independent
                        // movers without a ProyectilDelMod marker. Never hook the caster,
                        // UI, TiempoParado, player buffs or the other mod's own time stop.
                        "OrbeDelAbismo","SolDelAmanecer","Arenal","AnilloDeOla","Niebla","Campana",
                        "Charca","LlamaRastro","Horizonte","DadosEnElAire","Inundacion","Enjambre",
                        "Espejo","LluviaEstelar","GrietaDeLaFalla","TorreDeLuz","CampoDeGeiseres","Geoda",
                        "Jaula","PozaDeLava","Muralla","Poste","HazDelPaso","PortalDimensional",
                        "Pilares","Pista","MinaDePuas","FranjaDeLava","Reguero","Rejilla",
                        "Terremoto","Eco","Tajo","RosaEnElSuelo","Abismo","Vortice",
                        "EsferaCautiva","EstrellaNova","Tentaculo","Tunel","ZonaVacio","Ventarron",
                        "MuroDeLlamas","MuroDeEscudo","LanzaMagma","Detonacion","RocaRodante","AlmaDelEjecutado",
                        "Cometa","Arpon","BurbujaGrande","OrbeDeAgua","EsquirlaHielo"};
                    if(marker!=null){
                        Type[] types;
                        try{types=asm.GetTypes();}catch(ReflectionTypeLoadException ex){types=ex.Types;}
                        foreach(var candidate in types){
                            if(candidate==null || candidate==marker || candidate.IsAbstract || candidate.Namespace!="WolArcanos" ||
                               !typeof(MonoBehaviour).IsAssignableFrom(candidate))continue;
                            foreach(var field in candidate.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)){
                                if(field.FieldType==marker){names.Add(candidate.Name);break;}
                            }
                        }
                        // Keep the shared controller registered with WoL. Its OnDisable
                        // unregisters the projectile, so gate LateUpdate without toggling it.
                        Hook(patcher,marker.GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic),nameof(MarkerTick));
                    }
                    foreach(var name in names){
                        var type=asm.GetType("WolArcanos."+name);
                        if(type==null || !typeof(MonoBehaviour).IsAssignableFrom(type))continue;
                        var list=new List<FieldInfo>();
                        foreach(var key in new[]{"empieza","inicio","proximaChispa","nace","fin","proximoTic","proximoGranizo","desde","creado","lineaHasta","cargaDesde",
                            "destellaEn","proximaRafaga","proximoPolvo","proximoRastro","erupcionEn","proximoGolpe","rectaHasta","rojoHasta",
                            "proximaEstela","proximoDestello","proximoRayo","caeEn","hundeEn","sale","acaba","proximaColumna","proxima",
                            "apagadoEn","proximaForma","proximoDisparo","proximaBusqueda","apuntandoDesde","proximoDibujo","proximo","atrapadoEn","revientaEn","cayendoDesde",
                            "proximoMordisco","mordidaDesde","caeDesde","deshaceDesde","faseDesde","terminaEn","proximaOnda",
                            "proximoRelampago","relampagoHasta","proximaCadena","desvaneceDesde","proximasLlamas","proximaBocanada",
                            "terminadaEn","proximaTanda","finDesvanecer","proximoSonido","proximaQuemadura","proximoIntentoSonido",
                            "proximoChisporroteo","proximaMarca","proximaCeguera","proximaPolvareda","apagandoDesde","apagarEn","proximoTrazo","acaboEn","brotaEn","brotoEn","proximaVuelta","giraDesde",
                        "abiertaEn","abreEn","apagaDesde","apagado","brotanEn","caduca",
                        "caidaEn","cargadoHasta","cierreDesde","creada","estalla","estallaDesde",
                        "estallaEn","estallo","inicioFirma","juntarseDesde","ondaDesde","proximaDescarga",
                        "proximaNiebla","proximaRalentizacion","proximoEmpapado","proximoMagnetizar","proximoRepique","proximoTitileo",
                        "retiradaDesde","rotoDesde","sacudidaDesde","seVaEn","suena","terminadoEn",
                        "ultimaResonancia"}){
                            var f=type.GetField(key,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly);
                            if(f!=null && f.FieldType==typeof(float) && !f.IsInitOnly)list.Add(f);
                        }
                        // Unity continues pending Destroy timers even on disabled components.
                        // Only rewrite known projectile lifetime calls in the optional assembly.
                        string create=name=="MediaLuna"?"Lanzar":name=="MeteoroGigante"?"Caer":
                            name=="Alma"?"Arrancar":name=="Taladro"?"Crear":null;
                        if(create!=null){
                            foreach(var fn in type.GetMethods(BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)){
                                if(fn.Name!=create || fn.ContainsGenericParameters || fn.GetMethodBody()==null)continue;
                                try{patcher.Patch(fn,transpiler:new HarmonyMethod(typeof(FieldDestruction),"Transpiler"));}
                                catch(Exception ex){ChaosFlamePlugin.Log.LogWarning("Skipping optional lifetime hook "+name+": "+ex.GetBaseException().Message);}
                            }
                        }
                        clocks.Add(type,list);
                        TimeFields.Types.Add(type);
                        foreach(var tick in new[]{"Update","FixedUpdate","LateUpdate"}){
                            var m=type.GetMethod(tick,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly,null,Type.EmptyTypes,null);
                            Hook(patcher,m,nameof(Tick));
                        }
                    }
                    // Both plugins normally consume the same arrow key. Leave precisely one navigator.
                    var navigation=asm.GetType("WolArcanos.LibroElementos")?.GetMethod("AntesDeElegir",
                        BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                    if(navigation!=null && navigation.ReturnType==typeof(bool) && navigation.GetParameters().Length>0 &&
                        navigation.GetParameters()[0].ParameterType==typeof(SBElementPageUI))Hook(patcher,navigation,nameof(CombinedBook));
                    var stop=asm.GetType("WolArcanos.TiempoParado");
                    if(stop!=null && (wolEnemy=stop.GetField("enemigo",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public))!=null)
                        foreach(var k in new[]{"Congelar","Descongelar"}){
                            var m=stop.GetMethod(k,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                            Hook(patcher,m,nameof(Before),nameof(After));
                        }
                    ChaosFlamePlugin.Log.LogInfo("WoL Arcanos time bridge: "+clocks.Count+" effect types.");
                } catch(Exception e){ChaosFlamePlugin.Log.LogWarning("WoL Arcanos optional hooks: "+e);}
                break;
            }
        }
        // Juicio Celestial moves the blade from the caster's hand before
        // releasing it. Its in-hand sprite must follow a moving wizard, while
        // a detached blade must keep its height and its landing callback.
        private static bool HeldBlade(MonoBehaviour obj)=>celestialMode!=null &&
            obj.GetType()==celestialMode.DeclaringType && Convert.ToInt32(celestialMode.GetValue(obj))<2;
        internal static bool Attached(MonoBehaviour obj)=>clocks.ContainsKey(obj.GetType()) &&
            (obj.GetComponent<Entity>()!=null || HeldBlade(obj));
        private static bool CombinedBook(SBElementPageUI __0,ref bool __result){
            if(__0==null || __0.eleIconDict==null || !__0.eleIconDict.ContainsKey(TimeBook.Element))return true;
            __result=true;return false;
        }
        private static bool MarkerTick(MonoBehaviour __instance){
            return !ChaosTimeStop.Active || __instance.GetComponent<Entity>()!=null;
        }
        private static bool Tick(MonoBehaviour __instance){
            if(!ChaosTimeStop.Active && !SandActors.Opened)return true;
            if(__instance.GetComponent<Entity>()!=null || HeldBlade(__instance))return true;
            SandActors.Track(__instance);
            return ChaosTimeStop.CaptureSummon(__instance);
        }
        // A second stop may start or expire while the first is keeping the actor disabled.
        // Give WoL the logical state just for its own save/restore, then keep the outer freeze.
        private static void Before(object __instance,out Enemy __state){
            __state=wolEnemy.GetValue(__instance) as Enemy;
            if(__state==null || !paused.TryGetValue(__state,out var p)){__state=null;return;}
            Apply(__state,p);
        }
        private static void After(Enemy __state){
            if(__state==null || !paused.TryGetValue(__state,out var p))return;
            p.enabled=__state.enabled;
            __state.enabled=false;
            if(__state.anim!=null){p.speed=__state.anim.speed;__state.anim.speed=0;}
        }
        private static void Apply(Enemy e,Pause p){
            if(e==null)return;
            e.enabled=p.enabled;
            if(e.anim!=null)e.anim.speed=p.speed;
        }
        internal static void Hold(MonoBehaviour root,List<Action> undo){
            if(clocks.Count==0)return;
            if(root is Enemy e && wolEnemy!=null && !paused.ContainsKey(e)){
                var p=new Pause{enabled=e.enabled,speed=e.anim==null?1:e.anim.speed};
                paused.Add(e,p);
                undo.Add(()=>{paused.Remove(e);Apply(e,p);});
            }
            if(!clocks.TryGetValue(root.GetType(),out var fields) || fields.Count==0)return;
            float start=Time.time;
            undo.Add(()=>{
                if(root==null)return;
                float elapsed=Time.time-start;
                foreach(var field in fields){
                    float stamp=(float)field.GetValue(root);
                    if(stamp>=0)field.SetValue(root,stamp+elapsed);
                }
            });
        }
    }
}
