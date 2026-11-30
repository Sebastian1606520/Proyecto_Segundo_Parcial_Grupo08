using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;

namespace MoldeMVC_Core.Data
{
    // Los scripts guardan las fechas con la hora local de Ecuador marcada como UTC.
    // Este serializador las lee y escribe tal cual, sin convertir la zona horaria.
    public class FechaSerializer : SerializerBase<DateTime>
    {
        public override DateTime Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
        {
            var fecha = BsonUtils.ToDateTimeFromMillisecondsSinceEpoch(context.Reader.ReadDateTime());
            return DateTime.SpecifyKind(fecha, DateTimeKind.Unspecified);
        }

        public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, DateTime value)
        {
            var fecha = DateTime.SpecifyKind(value, DateTimeKind.Utc);
            context.Writer.WriteDateTime(BsonUtils.ToMillisecondsSinceEpoch(fecha));
        }
    }
}
