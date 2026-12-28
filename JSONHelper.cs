using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using System.Xml;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MauiAppMVVMDEMO.Helper
{
    public static class JSONHelper
    {
        #region GetJSONData


        public static T AssignJSONToDataClassByGivenFileName<T>(string fileName)
        {
            try
            {
                string jsonStr = GetJSONStrByGivenFileName(fileName);
                if (!string.IsNullOrEmpty(jsonStr))
                {
                    return JsonConvert.DeserializeObject<T>(jsonStr);
                }

            }
            catch //(Exception ex)
            {

            }
            return default(T);
        }
        public async static Task<T> AssignJSONToDataClassByGivenJSON<T>(string jsonStr)
        {
            try
            {
                if (!string.IsNullOrEmpty(jsonStr))
                {
                    return JsonConvert.DeserializeObject<T>(jsonStr);
                }

            }
            catch (Exception ex)
            {

            }
            return default(T);
        }

        public static object JSON_DeserializeObject(string jsonStr)
        {
            try
            {
                if (!string.IsNullOrEmpty(jsonStr))
                {
                    return JsonConvert.DeserializeObject(jsonStr);
                }

            }
            catch //(Exception ex)
            {

            }
            return default(object);
        }

        public static T AssignJSONToDataClassByGivenJSON<T>(string jsonStr, bool ignore)
        {
            try
            {
                if (!string.IsNullOrEmpty(jsonStr))
                {
                    //JObject gg = JsonConvert.DeserializeObject<JObject>(jsonStr);
                    //JsonConvert.DeserializeObject<T>(jsonStr);
                    //return JsonConvert.DeserializeObject<T>(jsonStr, new JsonSerializerSettings()
                    //{
                    //    ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore
                    //});
                    return JsonConvert.DeserializeObject<T>(jsonStr, new JsonSerializerSettings
                    {

                        ObjectCreationHandling = ObjectCreationHandling.Reuse,
                        //TypeNameHandling = TypeNameHandling.All,
                        DefaultValueHandling = DefaultValueHandling.Ignore,
                        // $type no longer needs to be first
                        //MetadataPropertyHandling = MetadataPropertyHandling.Ignore
                        ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore,
                        NullValueHandling = NullValueHandling.Ignore

                    });
                }

            }
            catch
            {

            }
            return default(T);
        }

        public static string ConvertDataClassToJSON(object dataObj)
        {
            return Newtonsoft.Json.JsonConvert.SerializeObject(dataObj);
        }
        //public static string ConvertDataClassToJSON(object dataObj, bool ignore)
        //{
        //    return JsonConvert.SerializeObject(dataObj, Formatting.Indented, new JsonSerializerSettings()
        //    {
        //        ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore
        //    });
        //    //return Newtonsoft.Json.JsonConvert.SerializeObject(dataObj);
        //}

        public static DataTable ConvertJSONToDataTable(string strJson)
        {
            return (DataTable)JsonConvert.DeserializeObject(strJson, (typeof(DataTable)));
        }

        public static DataSet ConvertJSONToDataSet(string strJson)
        {
            return JsonConvert.DeserializeObject<DataSet>(strJson);
        }

        public static string RemoveItemFrom_GivenJSON(string jsonStr, string item)
        {
            try
            {
                JObject jo = JObject.Parse(jsonStr);
                jo.Property(item).Remove();
                jsonStr = jo.ToString();
            }
            catch
            {

            }
            return jsonStr;
        }

        public static string GetItemValue_From_GivenJSON(string jsonStr, string item)
        {
            try
            {
                JObject jo = JObject.Parse(jsonStr);
                return jo[item].ToString();
            }
            catch
            {

            }
            return jsonStr;
        }

        public static string GetJSONStrByGivenFileName(string fileName)
        {
            try
            {
                string filePath = AppDomain.CurrentDomain.BaseDirectory + @"Files\" + fileName;
                if (File.Exists(filePath))
                {
                    using (StreamReader r = new StreamReader(filePath))
                    {
                        return r.ReadToEnd();
                    }
                }
                else
                {

                }
            }
            catch //(Exception ex)
            {

            }
            return string.Empty;
        }
        #endregion

        public static JObject ConvertJSONToJObject(string jsonStr)
        {
            return Newtonsoft.Json.JsonConvert.DeserializeObject<JObject>(jsonStr);
        }
        public static JArray ConvertJSONToJArray(string jsonStr)
        {
            return Newtonsoft.Json.JsonConvert.DeserializeObject<JArray>(jsonStr);
        }

        #region Not used

        //public JObject ConvertJSONToJObject(string jsonStr)
        //{
        //    return Newtonsoft.Json.JsonConvert.DeserializeObject<JObject>(jsonStr);
        //}
        //public JArray ConvertJSONToJArray(string jsonStr)
        //{
        //    return Newtonsoft.Json.JsonConvert.DeserializeObject<JArray>(jsonStr);
        //}

        //public dynamic ConvertJSONToDynamicObject(string result)
        //{
        //    dynamic stuff = Newtonsoft.Json.JsonConvert.DeserializeObject(result);
        //   return stuff;
        //}

        //public static string GetObjectDataToJSON(object p_object)
        //{
        //    return JsonConvert.SerializeObject(p_object);
        //}
        //public static T GetJSONToObject<T>(string p_object)
        //{
        //    return JsonConvert.DeserializeObject<T>(p_object);
        //}
        //public static List<T> GetJSONToObjectList<T>(string p_object)
        //{
        //    return JsonConvert.DeserializeObject<List<T>>(p_object);
        //}

        //public static T GetJSONToObject<>(string p_object)
        //{
        //    return JsonConvert.DeserializeObject<T>(p_object);
        //}
        //public static string AsJsonList<T>(List<T> tt)
        //{
        //    return new JavaScriptSerializer().Serialize(tt);
        //}
        //public static string AsJson<T>(T t)
        //{
        //    return new JavaScriptSerializer().Serialize(t);
        //}
        //public static List<T> AsObjectList<T>(string tt)
        //{
        //    return new JavaScriptSerializer().Deserialize<List<T>>(tt);
        //}
        //public static T AsObject<T>(string t)
        //{
        //    return new JavaScriptSerializer().Deserialize<T>(t);
        //}
        #endregion
    }
}
